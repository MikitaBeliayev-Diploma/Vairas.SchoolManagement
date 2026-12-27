namespace Vairas.SchoolManagement.Business;

/// <summary>
/// UserDeactivated is not coordinated with School. Admission already re-checks User Management status on every command,
/// so a deactivated user cannot act; this consumer surfaces the user's still-effective memberships and active
/// enrollments to each school's administrators without changing them.
/// </summary>
public sealed partial class SchoolService : IMembershipReviewService
{
    public const string DeactivationReason = "MemberDeactivated";

    public async Task<DeactivationOutcome> ConsumeUserDeactivatedAsync(
        UserDeactivatedEvent message,
        CancellationToken ct
    )
    {
        if (
            message.EventId == Guid.Empty
            || message.UserId == Guid.Empty
            || message.UserRevision < 1
            || message.Fingerprint is not { Length: 64 }
        )
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        await using (var read = await unitOfWork.BeginSharedTransactionAsync(false, ct))
        {
            var prior = await integrationInboxRepository.FindAsync(message.EventId, ct);
            if (prior is not null)
            {
                return prior.Fingerprint == message.Fingerprint
                    ? new(prior.Outcome, prior.ReviewsRaised)
                    : throw new ConflictException(FailureReasons.EventIdReused);
            }
        }
        var user = await activity.RoleProfilesAsync(message.UserId, ct);
        if (user.UserId != message.UserId || user.Revision < message.UserRevision)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        var raised = 0;
        string outcome;
        if (user.Status != "Inactive")
        {
            outcome = "UserActive";
        }
        else
        {
            foreach (var school in await schoolRepository.ListIdsOfUserAsync(message.UserId, user.StudentId, ct))
            {
                await using var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct);
                var now = await unitOfWork.NowAsync(ct);
                var existing = (await membershipReviewRepository.ListBySourceEventAsync(message.EventId, ct))
                    .Select(x => (x.TargetKind, x.TargetId))
                    .ToHashSet();
                var targets = new List<(string Kind, Guid Id, string Role)>();
                foreach (var m in await membershipRepository.ListOfUserAsync(message.UserId, ct))
                {
                    if (m.EndedAt is null || m.EndedAt > now)
                    {
                        targets.Add(("Membership", m.MembershipId, m.Role.ToString()));
                    }
                }

                if (user.StudentId is Guid student)
                {
                    foreach (var e in await enrollmentRepository.ListActiveOfStudentAsync(student, ct))
                    {
                        targets.Add(("Enrollment", e.EnrollmentId, "Student"));
                    }
                }

                foreach (var (kind, id, role) in targets.Where(x => !existing.Contains((x.Kind, x.Id))))
                {
                    membershipReviewRepository.Add(
                        new MembershipReview
                        {
                            ReviewId = Guid.NewGuid(),
                            SchoolId = school,
                            TargetKind = kind,
                            TargetId = id,
                            ReasonCode = DeactivationReason,
                            SubjectRole = role,
                            SubjectUserId = message.UserId,
                            SourceEventId = message.EventId,
                            RaisedAt = now,
                        }
                    );
                    raised++;
                }
                await transaction.CommitAsync(ct);
            }
            outcome = raised > 0 ? "ReviewsRaised" : "NoActiveRelationships";
        }
        await using var write = await unitOfWork.BeginSharedTransactionAsync(true, ct);
        var concurrent = await integrationInboxRepository.FindAsync(message.EventId, ct);
        if (concurrent is not null)
        {
            return new(concurrent.Outcome, concurrent.ReviewsRaised);
        }

        integrationInboxRepository.Add(
            new SchoolIntegrationInbox
            {
                EventId = message.EventId,
                Producer = "user",
                EventType = "UserDeactivated",
                Fingerprint = message.Fingerprint,
                Outcome = outcome,
                ReviewsRaised = raised,
                ProcessedAt = await unitOfWork.NowAsync(ct),
            }
        );
        await write.CommitAsync(ct);
        return new(outcome, raised);
    }

    public async Task<IReadOnlyList<MembershipReviewResponse>> MembershipReviewsAsync(
        Guid school,
        bool includeResolved,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await Open(school, actor, true, false, ct);
        return (await membershipReviewRepository.ListAsync(includeResolved, ct))
            .OrderBy(x => x.RaisedAt)
            .ThenBy(x => x.ReviewId)
            .Select(ReviewDto)
            .ToArray();
    }

    public async Task<MembershipReviewResponse> ResolveMembershipReviewAsync(
        Guid school,
        Guid review,
        ResolveMembershipReviewRequest request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(review);
        var note = request.Note?.Trim() ?? "";
        if (note.Length is < 1 or > 500)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        await using var transaction = await Open(school, actor, true, true, ct);
        var row = await membershipReviewRepository.FindAsync(review, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (row.ResolvedAt is not null)
        {
            return row.ResolvedByUserId == actor.UserId && row.ResolutionNote == note
                ? ReviewDto(row)
                : throw new ConflictException(FailureReasons.ReviewAlreadyResolved);
        }

        row.ResolvedAt = await unitOfWork.NowAsync(ct);
        row.ResolvedByUserId = actor.UserId;
        row.ResolutionNote = note;
        await transaction.CommitAsync(ct);
        return ReviewDto(row);
    }

    /// <summary>The reasons an identity hold may state. Each blocks planning and booking for the enrollment until resolved.</summary>
    public static readonly IReadOnlySet<string> IdentityHoldReasons = new HashSet<string>(StringComparer.Ordinal)
    {
        "IDENTITY_UNVERIFIED",
        "IDENTITY_AMBIGUOUS",
        "IDENTITY_DUPLICATE_SUSPECTED",
    };

    /// <summary>
    /// AC-087: put an enrollment on hold until the identity of its learner is corrected. Nothing is merged, ended or
    /// guessed: the hold only blocks planning and booking, and an administrator lifts it by recording the correction.
    /// </summary>
    public async Task<MembershipReviewResponse> RaiseIdentityHoldAsync(
        Guid school,
        Guid enrollment,
        RaiseIdentityHoldRequest request,
        Guid operation,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(enrollment);
        SchoolRules.Id(operation);
        if (request?.Reason is not { } reason || !IdentityHoldReasons.Contains(reason))
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        await using var transaction = await Open(school, actor, true, true, ct);
        var row = await enrollmentRepository.FindAsync(enrollment, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        var replay = await membershipReviewRepository.FindOfEnrollmentBySourceAsync(operation, enrollment, ct);
        if (replay is not null)
        {
            return replay.SchoolId == school && replay.ReasonCode == reason
                ? ReviewDto(replay)
                : throw new ConflictException(FailureReasons.IdempotencyKeyReused);
        }

        if (
            (await membershipReviewRepository.ListOpenOfEnrollmentAsync(enrollment, ct)).Any(x =>
                IdentityHoldReasons.Contains(x.ReasonCode)
            )
        )
        {
            throw new ConflictException(FailureReasons.IdentityHoldExists);
        }
        // The subject is the account the learner profile is bound to, when there is one; an absent binding is itself the problem.
        Guid subject;
        try
        {
            subject = (await activity.BindingAsync("Student", row.StudentId, ct)).UserId;
        }
        catch (VairasBaseException e) when (e is NotFoundException or ForbiddenException)
        {
            subject = Guid.Empty;
        }
        var hold = new MembershipReview
        {
            ReviewId = Guid.NewGuid(),
            SchoolId = school,
            TargetKind = "Enrollment",
            TargetId = enrollment,
            ReasonCode = reason,
            SubjectRole = "Student",
            SubjectUserId = subject,
            SourceEventId = operation,
            RaisedAt = await unitOfWork.NowAsync(ct),
        };
        membershipReviewRepository.Add(hold);
        await transaction.CommitAsync(ct);
        return ReviewDto(hold);
    }

    private static MembershipReviewResponse ReviewDto(MembershipReview x) =>
        new(
            x.ReviewId,
            x.SchoolId,
            x.TargetKind,
            x.TargetId,
            x.ReasonCode,
            x.SubjectRole,
            x.SubjectUserId,
            x.SourceEventId,
            x.RaisedAt,
            x.ResolvedAt,
            x.ResolvedByUserId,
            x.ResolutionNote
        );
}
