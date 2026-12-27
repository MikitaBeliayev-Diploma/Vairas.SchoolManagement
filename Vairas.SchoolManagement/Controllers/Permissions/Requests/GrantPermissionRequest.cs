namespace Vairas.SchoolManagement.Controllers.Permissions.Requests;

/// <summary>Grant a special permission to an existing school membership.</summary>
public sealed record GrantPermissionRequest(string Permission);
