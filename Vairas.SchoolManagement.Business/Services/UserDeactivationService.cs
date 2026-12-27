namespace Vairas.SchoolManagement.Business.Services;

/// <summary>
/// UserDeactivated is not coordinated with School. Admission already re-checks User Management status on every command,
/// so a deactivated user cannot act; this consumer surfaces the user's still-effective memberships and active
/// enrollments to each school's administrators without changing them.
/// </summary>
public sealed class UserDeactivationService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IMembershipReviewRepository membershipReviewRepository,
    IEnrollmentRepository enrollmentRepository,
    IIntegrationInboxRepository integrationInboxRepository,
    IUserActivity activity
) : IUserDeactivationService
{
    /// <summary>
    /// An event is processed once: the same event again gets the outcome recorded for it. A review is raised in
    /// every school for each membership and each active enrollment the deactivated user still has there.
    /// </summary>
    public async Task<DeactivationOutcomeDto> ConsumeUserDeactivatedAsync(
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

        var processed = await FindProcessedAsync(message, ct);
        if (processed is not null)
        {
            return processed;
        }

        var user = await activity.RoleProfilesAsync(message.UserId, ct);
        if (user.UserId != message.UserId || user.Revision < message.UserRevision)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        if (user.Status != "Inactive")
        {
            return await RecordProcessedAsync(message, "UserActive", 0, ct);
        }

        var raised = 0;
        foreach (var school in await schoolRepository.ListIdsOfUserAsync(message.UserId, user.StudentId, ct))
        {
            raised += await RaiseReviewsAsync(school, message, user.StudentId, ct);
        }

        return await RecordProcessedAsync(message, raised > 0 ? "ReviewsRaised" : "NoActiveRelationships", raised, ct);
    }

    private async Task<DeactivationOutcomeDto?> FindProcessedAsync(UserDeactivatedEvent message, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginSharedTransactionAsync(false, ct);
        var prior = await integrationInboxRepository.FindAsync(message.EventId, ct);
        if (prior is null)
        {
            return null;
        }

        return prior.Fingerprint == message.Fingerprint
            ? new(prior.Outcome, prior.ReviewsRaised)
            : throw new ConflictException(FailureReasons.EventIdReused);
    }

    /// <summary>
    /// Reviews this event has already raised in the school are not raised again, so an event that failed half-way
    /// can be delivered once more.
    /// </summary>
    private async Task<int> RaiseReviewsAsync(
        Guid school,
        UserDeactivatedEvent message,
        Guid? studentId,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct);
        var now = await unitOfWork.NowAsync(ct);
        var raisedBefore = (await membershipReviewRepository.ListBySourceEventAsync(message.EventId, ct))
            .Select(x => (x.TargetKind, x.TargetId))
            .ToHashSet();
        var targets = new List<(string Kind, Guid Id, string Role)>();
        foreach (var membership in await membershipRepository.ListOfUserAsync(message.UserId, ct))
        {
            if (membership.EndedAt is null || membership.EndedAt > now)
            {
                targets.Add(("Membership", membership.MembershipId, membership.Role.ToString()));
            }
        }

        if (studentId is Guid student)
        {
            foreach (var enrollment in await enrollmentRepository.ListActiveOfStudentAsync(student, ct))
            {
                targets.Add(("Enrollment", enrollment.EnrollmentId, "Student"));
            }
        }

        var raised = 0;
        foreach (var (kind, id, role) in targets.Where(x => !raisedBefore.Contains((x.Kind, x.Id))))
        {
            membershipReviewRepository.Add(
                new MembershipReview
                {
                    ReviewId = Guid.NewGuid(),
                    SchoolId = school,
                    TargetKind = kind,
                    TargetId = id,
                    ReasonCode = MembershipReviewReasons.MemberDeactivated,
                    SubjectRole = role,
                    SubjectUserId = message.UserId,
                    SourceEventId = message.EventId,
                    RaisedAt = now,
                }
            );
            raised++;
        }

        await transaction.CommitAsync(ct);
        return raised;
    }

    /// <summary>If the same event was processed at the same time, the outcome recorded first is the answer.</summary>
    private async Task<DeactivationOutcomeDto> RecordProcessedAsync(
        UserDeactivatedEvent message,
        string outcome,
        int raised,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginSharedTransactionAsync(true, ct);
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
        await transaction.CommitAsync(ct);
        return new(outcome, raised);
    }
}
