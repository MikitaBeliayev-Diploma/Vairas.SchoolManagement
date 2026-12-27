namespace Vairas.SchoolManagement.Integrations;

/// <summary>What Authentication answers about the session a user token belongs to.</summary>
public sealed record SessionValidationResponse(bool Active, Guid IdentityId, Guid SessionId, DateTimeOffset ValidUntil);
