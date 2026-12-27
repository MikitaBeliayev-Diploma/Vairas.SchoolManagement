namespace Vairas.SchoolManagement.Controllers.Permissions.Requests;

/// <summary>Explicit accountable reason for revoking a permission.</summary>
public sealed record RevokePermissionRequest(string Reason);
