namespace Vairas.SchoolManagement.Controllers.Internal.Requests;

/// <summary>Read-only staff provisioning request compatible with existing User Management.</summary>
public sealed record SchoolAuthorityRequest(
    Guid ActorUserId,
    Guid TargetUserId,
    Guid SchoolId,
    Guid? InvitationId,
    SchoolRole Role,
    bool Bootstrap
);
