namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Validate that a School rule references an authorized same-school resource.</summary>
public sealed record CheckRuleScopeCommand(Guid SchoolId, Guid ActorUserId, string ScopeKind, Guid? ScopeResourceId);
