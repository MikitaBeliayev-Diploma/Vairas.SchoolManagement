namespace Vairas.SchoolManagement.Mappings;

/// <summary>Between the HTTP contract and the business layer.</summary>
public static class SchedulingMappings
{
    public static CheckPlanningReferencesCommand ToCommand(this PlanningReferencesRequest request)
    {
        return new(request.SchoolId, request.ActorUserId, request.EnrollmentIds, request.GroupIds, request.TeacherIds);
    }

    public static PlanningReferencesResponse ToResponse(this PlanningReferencesDto dto)
    {
        return new(dto.Allowed, dto.SchoolId, dto.ActorUserId, dto.IneligibleTeacherIds);
    }

    public static CheckRuleScopeCommand ToCommand(this RuleScopeRequest request)
    {
        return new(request.SchoolId, request.ActorUserId, request.ScopeKind, request.ScopeResourceId);
    }

    public static RuleScopeResponse ToResponse(this RuleScopeDto dto)
    {
        return new(dto.Allowed, dto.SchoolId, dto.ActorUserId, dto.ScopeKind, dto.ScopeResourceId);
    }

    public static SchedulingDecision ToResponse(this SchedulingDecisionDto dto)
    {
        return new(
            dto.SchoolId,
            dto.OperationId,
            dto.BeforeRevision,
            dto.AfterRevision,
            dto.PayloadHash,
            dto.LocalApplied,
            dto.State
        );
    }

    public static LessonPlacement ToModel(this SchedulingInput request)
    {
        return new(
            request.SchoolId,
            request.BranchId,
            request.TeacherId,
            request.Category,
            request.StartsAt,
            request.EndsAt,
            request.EnrollmentId,
            request.StudentId,
            request.VehicleId,
            request.GroupId
        );
    }

    public static SchedulingParticipant ToResponse(this SchedulingParticipantDto dto)
    {
        return new(dto.EnrollmentId, dto.StudentId);
    }

    public static SchedulingSnapshot ToResponse(this SchedulingSnapshotDto dto)
    {
        return new(
            dto.SchoolId,
            dto.SchoolRevision,
            dto.ActingUserId,
            dto.TeacherId,
            dto.BranchId,
            dto.Allowed,
            dto.Administrator,
            dto.RuleOwner,
            dto.CanCorrect,
            dto.TeacherAssessor,
            dto.TeacherMember,
            dto.EnrollmentId,
            dto.StudentId,
            dto.GroupId,
            dto.MembershipRevision,
            dto.Category,
            dto.Participants.Select(x => x.ToResponse()).ToArray(),
            dto.StartsAt,
            dto.EndsAt,
            dto.ValidUntil
        );
    }

    public static BuildSchedulingSnapshotCommand ToCommand(this SchedulingSnapshotRequest request)
    {
        return new(request.Request.ToModel(), request.ActorUserId, request.Allocating);
    }
}
