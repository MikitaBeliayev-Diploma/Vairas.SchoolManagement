namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Exact owner/resource echo; no admission is inferred from existence alone.</summary>
public sealed record RuleScopeDto(
    bool Allowed,
    Guid SchoolId,
    Guid ActorUserId,
    string ScopeKind,
    Guid? ScopeResourceId
);
