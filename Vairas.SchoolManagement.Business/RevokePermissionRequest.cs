namespace Vairas.SchoolManagement.Business;

/// <summary>Explicit accountable reason for revoking a permission.</summary>
public sealed record RevokePermissionRequest(string Reason);
