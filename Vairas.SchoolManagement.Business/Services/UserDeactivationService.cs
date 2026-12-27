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
}
