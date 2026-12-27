namespace Vairas.SchoolManagement.Business.Services;

public sealed class MembershipReviewService(
    IUnitOfWork unitOfWork,
    IMembershipReviewRepository membershipReviewRepository,
    IEnrollmentRepository enrollmentRepository,
    ISchoolAdmission admission,
    IUserActivity activity
) : IMembershipReviewService
{
    public async Task<IReadOnlyList<MembershipReviewResponse>> MembershipReviewsAsync(
        Guid school,
        bool includeResolved,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await admission.OpenAsync(school, actor, administrator: true, write: false, ct);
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

        await using var transaction = await admission.OpenAsync(school, actor, administrator: true, write: true, ct);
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
        if (request?.Reason is not { } reason || !MembershipReviewReasons.IdentityHolds.Contains(reason))
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        await using var transaction = await admission.OpenAsync(school, actor, administrator: true, write: true, ct);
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
                MembershipReviewReasons.IdentityHolds.Contains(x.ReasonCode)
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
