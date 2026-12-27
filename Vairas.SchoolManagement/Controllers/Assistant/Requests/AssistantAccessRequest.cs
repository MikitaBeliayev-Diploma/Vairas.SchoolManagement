namespace Vairas.SchoolManagement.Controllers.Assistant.Requests;

/// <summary>Minimal tenant access query from the authenticated Chat Backend workload.</summary>
public sealed record AssistantAccessRequest(Guid SchoolId, Guid ActorUserId);
