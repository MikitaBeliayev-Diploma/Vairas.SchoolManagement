namespace Vairas.SchoolManagement.Business.Services;

public sealed class LearningEventWriter(
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    ILearningOutboxRepository learningOutboxRepository,
    TimeProvider clock
) : ILearningEventWriter
{
    public async Task QueueLearningEvents(
        SchoolCoordination coordination,
        SchoolChangeRequest request,
        CancellationToken ct
    )
    {
        var school = coordination.SchoolId;
        var now = clock.GetUtcNow();
        if (
            request.Kind is "CreateEnrollment" or "EndEnrollment"
            || request.Kind == "AcceptInvitation" && request.Status == "Student"
        )
        {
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
            learningOutboxRepository.Add(
                new SchoolLearningOutbox
                {
                    Id = Guid.NewGuid(),
                    SchoolId = school,
                    AggregateId = id,
                    AggregateVersion = enrollment.Revision,
                    EventType =
                        enrollment.Status == EnrollmentStatus.Active ? "StudentEnrollmentStarted"
                        : enrollment.Status == EnrollmentStatus.Completed ? "StudentEnrollmentCompleted"
                        : "StudentEnrollmentEnded",
                    Payload = CoordinationWire.Save(payload),
                    CorrelationId = coordination.OperationId.ToString("D"),
                    OccurredAt = now,
                    NextAttemptAt = now,
                }
            );
        }
        // Group and membership facts are published for subscribers that keep their own projections (AsyncAPI: school-management).
        void Fact(string type, Guid aggregate, object payload) =>
            learningOutboxRepository.Add(
                new SchoolLearningOutbox
                {
                    Id = Guid.NewGuid(),
                    SchoolId = school,
                    AggregateId = aggregate,
                    AggregateVersion = coordination.AfterRevision,
                    EventType = type,
                    Payload = CoordinationWire.Save(payload),
                    CorrelationId = coordination.OperationId.ToString("D"),
                    OccurredAt = now,
                    NextAttemptAt = now,
                }
            );
        if (request.Kind is "AssignGroup" or "RemoveGroup" && request.GroupId is Guid memberGroup)
        {
            Fact(
                request.Kind == "AssignGroup" ? "StudentAssignedToGroup" : "StudentRemovedFromGroup",
                memberGroup,
                new
                {
                    schoolId = school,
                    enrollmentId = request.TargetId,
                    groupId = memberGroup,
                    effectiveAt = coordination.EffectiveFrom,
                }
            );
        }

        if (request.Kind == "AssignTeacher" && request.TeacherId is Guid assignedTeacher)
        {
            Fact(
                "TeacherAssignedToGroup",
                request.TargetId,
                new
                {
                    schoolId = school,
                    groupId = request.TargetId,
                    teacherId = assignedTeacher,
                    assignedAt = coordination.EffectiveFrom,
                }
            );
        }

        if (request.Kind == "EndMembership")
        {
            var member = await membershipRepository.FindAsync(request.TargetId, ct)
                ?? throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            Fact(
                "SchoolMembershipEnded",
                member.MembershipId,
                new
                {
                    schoolId = school,
                    membershipId = member.MembershipId,
                    userId = member.UserId,
                    role = member.Role.ToString(),
                    endedAt = coordination.EffectiveFrom,
                }
            );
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
            learningOutboxRepository.Add(
                new SchoolLearningOutbox
                {
                    Id = Guid.NewGuid(),
                    SchoolId = school,
                    AggregateId = school,
                    AggregateVersion = coordination.AfterRevision,
                    EventType = "SchoolLearningAuthorityChanged",
                    Payload = CoordinationWire.Save(
                        new
                        {
                            schoolId = school,
                            schoolRevision = coordination.AfterRevision,
                            changeKind = request.Kind,
                            effectiveAt = coordination.EffectiveFrom,
                        }
                    ),
                    CorrelationId = coordination.OperationId.ToString("D"),
                    OccurredAt = now,
                    NextAttemptAt = now,
                }
            );
        }
    }
}
