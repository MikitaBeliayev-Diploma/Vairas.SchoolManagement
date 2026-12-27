namespace Vairas.SchoolManagement.Controllers.Scheduling.Responses;

/// <summary>Allowed only when the actor administers the school and every named resource is the school's own.</summary>
/// <summary>IneligibleTeacherIds: teachers of this school who cannot be planned now (membership ended or user inactive);
/// a draft keeps them as a named problem (AC-009). A teacher who never belonged to the school is a plain denial.</summary>
public sealed record PlanningReferencesResponse(
    bool Allowed,
    Guid SchoolId,
    Guid ActorUserId,
    Guid[]? IneligibleTeacherIds = null
);
