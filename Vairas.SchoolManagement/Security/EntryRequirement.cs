namespace Vairas.SchoolManagement.Security;

public sealed record EntryRequirement(string? Scope = null) : IAuthorizationRequirement;
