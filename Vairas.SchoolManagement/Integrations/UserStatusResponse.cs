namespace Vairas.SchoolManagement.Integrations;

/// <summary>What User Management answers about whether a user is active.</summary>
public sealed record UserStatusResponse(Guid UserId, bool Active);
