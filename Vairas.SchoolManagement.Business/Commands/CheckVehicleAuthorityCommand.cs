namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Exact read-only Vehicle Management authority query; no membership is created or consumed.</summary>
public sealed record CheckVehicleAuthorityCommand(
    Guid SchoolId,
    Guid? BranchId = null,
    Guid? ActorUserId = null,
    Guid? TeacherId = null,
    Guid? SchoolMembershipId = null
);
