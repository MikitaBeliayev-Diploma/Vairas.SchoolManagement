namespace Vairas.SchoolManagement.Business.Services;

public sealed class LearningEventWriter(
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    ILearningOutboxRepository learningOutboxRepository,
    TimeProvider clock
) : ILearningEventWriter
{
    /// <summary>
    /// The events of a change go to the outbox in the transaction that applies the change, so they are published
    /// exactly when the change is. The enrollment event comes first, then the fact about a group or a membership,
    /// then the notice that the rights LearningTracking relies on have changed.
    /// </summary>
    public async Task QueueAsync(SchoolCoordination coordination, SchoolChangeCommand request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (
            request.Kind is SchoolChangeKinds.CreateEnrollment or SchoolChangeKinds.EndEnrollment
            || request.Kind == SchoolChangeKinds.AcceptInvitation && request.Status == "Student"
        )
        {
            await QueueEnrollmentEventAsync(coordination, request, now, ct);
        }

        // Group and membership facts are published for subscribers that keep their own projections (AsyncAPI: school-management).
        if (
            request.Kind is SchoolChangeKinds.AssignGroup or SchoolChangeKinds.RemoveGroup
            && request.GroupId is Guid groupId
        )
        {
            QueueGroupEvent(coordination, request, groupId, now);
        }

        if (request.Kind == SchoolChangeKinds.AssignTeacher && request.TeacherId is Guid teacherId)
        {
            QueueTeacherEvent(coordination, request, teacherId, now);
        }

        if (request.Kind == SchoolChangeKinds.EndMembership)
        {
            await QueueMembershipEventAsync(coordination, request, now, ct);
        }

        if (
            request.Kind
            is SchoolChangeKinds.EndMembership
                or SchoolChangeKinds.GrantPermission
                or SchoolChangeKinds.RevokePermission
                or SchoolChangeKinds.SchoolStatus
                or SchoolChangeKinds.BranchStatus
                or SchoolChangeKinds.AssignTeacher
                or SchoolChangeKinds.AssignGroup
                or SchoolChangeKinds.RemoveGroup
        )
        {
            QueueAuthorityChanged(coordination, request, now);
        }
    }

    /// <summary>
    /// An enrollment that starts is described from the command, because its row is not saved yet; one that ends is
    /// read, already in the status the change gave it.
    /// </summary>
    private async Task QueueEnrollmentEventAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var school = coordination.SchoolId;
        if (request.Kind != SchoolChangeKinds.EndEnrollment)
        {
            QueueEnrollmentStarted(
                coordination,
                coordination.ResultId,
                request.StudentId!.Value,
                request.Category!,
                1,
                now
            );
            return;
        }

        var id = request.TargetId;
        var enrollment = await enrollmentRepository.FindAsync(id, ct)
            ?? throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        if (enrollment.Status == EnrollmentStatus.Active)
        {
            QueueEnrollmentStarted(
                coordination,
                id,
                enrollment.StudentId,
                enrollment.CategoryCode,
                enrollment.Revision,
                now
            );
            return;
        }

        if (enrollment.Status == EnrollmentStatus.Completed)
        {
            Queue(
                coordination,
                LearningEventTypes.StudentEnrollmentCompleted,
                id,
                enrollment.Revision,
                new StudentEnrollmentCompletedEvent(school, id, coordination.EffectiveFrom),
                now
            );
            return;
        }

        Queue(
            coordination,
            LearningEventTypes.StudentEnrollmentEnded,
            id,
            enrollment.Revision,
            new StudentEnrollmentEndedEvent(school, id, enrollment.Status.ToString(), coordination.EffectiveFrom),
            now
        );
    }

    private void QueueEnrollmentStarted(
        SchoolCoordination coordination,
        Guid enrollmentId,
        Guid studentId,
        string categoryCode,
        long revision,
        DateTimeOffset now
    )
    {
        Queue(
            coordination,
            LearningEventTypes.StudentEnrollmentStarted,
            enrollmentId,
            revision,
            new StudentEnrollmentStartedEvent(
                coordination.SchoolId,
                enrollmentId,
                studentId,
                categoryCode,
                coordination.EffectiveFrom
            ),
            now
        );
    }

    private void QueueGroupEvent(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        Guid groupId,
        DateTimeOffset now
    )
    {
        Queue(
            coordination,
            request.Kind == SchoolChangeKinds.AssignGroup
                ? LearningEventTypes.StudentAssignedToGroup
                : LearningEventTypes.StudentRemovedFromGroup,
            groupId,
            coordination.AfterRevision,
            new StudentGroupChangedEvent(coordination.SchoolId, request.TargetId, groupId, coordination.EffectiveFrom),
            now
        );
    }

    private void QueueTeacherEvent(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        Guid teacherId,
        DateTimeOffset now
    )
    {
        Queue(
            coordination,
            LearningEventTypes.TeacherAssignedToGroup,
            request.TargetId,
            coordination.AfterRevision,
            new TeacherAssignedToGroupEvent(
                coordination.SchoolId,
                request.TargetId,
                teacherId,
                coordination.EffectiveFrom
            ),
            now
        );
    }

    private async Task QueueMembershipEventAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var membership = await membershipRepository.FindAsync(request.TargetId, ct)
            ?? throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        Queue(
            coordination,
            LearningEventTypes.SchoolMembershipEnded,
            membership.MembershipId,
            coordination.AfterRevision,
            new SchoolMembershipEndedEvent(
                coordination.SchoolId,
                membership.MembershipId,
                membership.UserId,
                membership.Role.ToString(),
                coordination.EffectiveFrom
            ),
            now
        );
    }

    private void QueueAuthorityChanged(SchoolCoordination coordination, SchoolChangeCommand request, DateTimeOffset now)
    {
        Queue(
            coordination,
            LearningEventTypes.SchoolLearningAuthorityChanged,
            coordination.SchoolId,
            coordination.AfterRevision,
            new SchoolLearningAuthorityChangedEvent(
                coordination.SchoolId,
                coordination.AfterRevision,
                request.Kind,
                coordination.EffectiveFrom
            ),
            now
        );
    }

    private void Queue<TPayload>(
        SchoolCoordination coordination,
        string type,
        Guid aggregateId,
        long aggregateVersion,
        TPayload payload,
        DateTimeOffset now
    )
    {
        learningOutboxRepository.Add(
            new SchoolLearningOutbox
            {
                Id = Guid.NewGuid(),
                SchoolId = coordination.SchoolId,
                AggregateId = aggregateId,
                AggregateVersion = aggregateVersion,
                EventType = type,
                Payload = CoordinationWire.Save(payload),
                CorrelationId = coordination.OperationId.ToString("D"),
                OccurredAt = now,
                NextAttemptAt = now,
            }
        );
    }
}
