namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Current access epoch, never an identity or business permission substitute.</summary>
public sealed record AssistantAccessDto(
    Guid SchoolId,
    Guid ActorUserId,
    bool Allowed,
    bool CanAudit,
    string AccessStamp,
    DateTimeOffset ValidUntil
);
