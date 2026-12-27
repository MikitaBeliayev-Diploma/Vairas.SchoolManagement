namespace Vairas.SchoolManagement.Controllers.Assistant.Responses;

/// <summary>Current access epoch, never an identity or business permission substitute.</summary>
public sealed record AssistantAccessResponse(
    Guid SchoolId,
    Guid ActorUserId,
    bool Allowed,
    bool CanAudit,
    string AccessStamp,
    DateTimeOffset ValidUntil
);
