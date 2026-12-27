namespace Vairas.SchoolManagement.Security.Authorization;

public sealed record SchoolEntryRequirement(string? Scope = null) : IAuthorizationRequirement;
