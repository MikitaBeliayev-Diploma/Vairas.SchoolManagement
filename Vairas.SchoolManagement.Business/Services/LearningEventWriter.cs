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
    public async Task QueueAsync(SchoolCoordination coordination, SchoolChangeRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (
            request.Kind is "CreateEnrollment" or "EndEnrollment"
            || request.Kind == "AcceptInvitation" && request.Status == "Student"
        )
        {
            await QueueEnrollmentEventAsync(coordination, request, now, ct);
        }

        // Group and membership facts are published for subscribers that keep their own projections (AsyncAPI: school-management).
        if (request.Kind is "AssignGroup" or "RemoveGroup" && request.GroupId is Guid groupId)
        {
            QueueGroupEvent(coordination, request, groupId, now);
        }

        if (request.Kind == "AssignTeacher" && request.TeacherId is Guid teacherId)
        {
            QueueTeacherEvent(coordination, request, teacherId, now);
        }

        if (request.Kind == "EndMembership")
        {
            await QueueMembershipEventAsync(coordination, request, now, ct);
        }

        if (
            request.Kind
            is "EndMembership"
                or "GrantPermission"
                or "RevokePermission"
                or "SchoolStatus"
                or "BranchStatus"
                or "AssignTeacher"
                or "AssignGroup"
                or "RemoveGroup"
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
        SchoolChangeRequest request,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var school = coordination.SchoolId;
        var id = request.Kind == "EndEnrollment" ? request.TargetId : coordination.ResultId;
        var enrollment =
            request.Kind == "EndEnrollment"
                ? await enrollmentRepository.FindAsync(id, ct)
                    ?? throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable)
                : new StudentEnrollment
                {
                    EnrollmentId = id,
                    SchoolId = school,
                    StudentId = request.StudentId!.Value,
                    CategoryCode = request.Category!,
                    Revision = 1,
                    Status = EnrollmentStatus.Active,
                };
        object payload =
            enrollment.Status == EnrollmentStatus.Active
                ? new
                {
                    schoolId = school,
                    enrollmentId = id,
                    studentId = enrollment.StudentId,
                    drivingLicenseCategory = enrollment.CategoryCode,
                    startedAt = coordination.EffectiveFrom,
                }
            : enrollment.Status == EnrollmentStatus.Completed
                ? new
                {
                    schoolId = school,
                    enrollmentId = id,
                    completedAt = coordination.EffectiveFrom,
                }
            : new
            {
                schoolId = school,
                enrollmentId = id,
                endReason = enrollment.Status.ToString(),
                endedAt = coordination.EffectiveFrom,
            };
        var type =
            enrollment.Status == EnrollmentStatus.Active ? "StudentEnrollmentStarted"
            : enrollment.Status == EnrollmentStatus.Completed ? "StudentEnrollmentCompleted"
            : "StudentEnrollmentEnded";
        Queue(coordination, type, id, enrollment.Revision, payload, now);
    }

    private void QueueGroupEvent(
        SchoolCoordination coordination,
        SchoolChangeRequest request,
        Guid groupId,
        DateTimeOffset now
    )
    {
        Queue(
            coordination,
            request.Kind == "AssignGroup" ? "StudentAssignedToGroup" : "StudentRemovedFromGroup",
            groupId,
            coordination.AfterRevision,
            new
            {
                schoolId = coordination.SchoolId,
                enrollmentId = request.TargetId,
                groupId,
                effectiveAt = coordination.EffectiveFrom,
            },
            now
        );
    }

    private void QueueTeacherEvent(
        SchoolCoordination coordination,
        SchoolChangeRequest request,
        Guid teacherId,
        DateTimeOffset now
    )
    {
        Queue(
            coordination,
            "TeacherAssignedToGroup",
            request.TargetId,
            coordination.AfterRevision,
            new
            {
                schoolId = coordination.SchoolId,
                groupId = request.TargetId,
                teacherId,
                assignedAt = coordination.EffectiveFrom,
            },
            now
        );
    }

    private async Task QueueMembershipEventAsync(
        SchoolCoordination coordination,
        SchoolChangeRequest request,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var membership = await membershipRepository.FindAsync(request.TargetId, ct)
            ?? throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        Queue(
            coordination,
            "SchoolMembershipEnded",
            membership.MembershipId,
            coordination.AfterRevision,
            new
            {
                schoolId = coordination.SchoolId,
                membershipId = membership.MembershipId,
                userId = membership.UserId,
                role = membership.Role.ToString(),
                endedAt = coordination.EffectiveFrom,
            },
            now
        );
    }

    private void QueueAuthorityChanged(SchoolCoordination coordination, SchoolChangeRequest request, DateTimeOffset now)
    {
        Queue(
            coordination,
            "SchoolLearningAuthorityChanged",
            coordination.SchoolId,
            coordination.AfterRevision,
            new
            {
                schoolId = coordination.SchoolId,
                schoolRevision = coordination.AfterRevision,
                changeKind = request.Kind,
                effectiveAt = coordination.EffectiveFrom,
            },
            now
        );
    }

    private void Queue(
        SchoolCoordination coordination,
        string type,
        Guid aggregateId,
        long aggregateVersion,
        object payload,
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
