namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Minimal tenant access query from the authenticated Chat Backend workload.</summary>
public sealed record CheckAssistantAccessCommand(Guid SchoolId, Guid ActorUserId);
