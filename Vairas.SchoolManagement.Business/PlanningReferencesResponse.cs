namespace Vairas.SchoolManagement.Business;

/// <summary>Allowed only when the actor administers the school and every named resource is the school's own.</summary>
public sealed record PlanningReferencesResponse(bool Allowed,Guid SchoolId,Guid ActorUserId);
