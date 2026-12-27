namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Read-only staff provisioning request compatible with existing User Management.</summary>
public sealed record CheckSchoolAuthorityCommand(
    Guid ActorUserId,
    Guid TargetUserId,
    Guid SchoolId,
    Guid? InvitationId,
    SchoolRole Role,
    bool Bootstrap
);
