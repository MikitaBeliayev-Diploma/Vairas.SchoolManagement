namespace Vairas.SchoolManagement.Controllers.Scheduling.Requests;

/// <summary>Validate that a School rule references an authorized same-school resource.</summary>
public sealed record RuleScopeRequest(Guid SchoolId, Guid ActorUserId, string ScopeKind, Guid? ScopeResourceId);
