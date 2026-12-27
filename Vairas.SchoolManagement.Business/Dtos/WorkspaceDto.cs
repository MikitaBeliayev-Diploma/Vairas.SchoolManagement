namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Current school membership context for the authenticated user.</summary>
public sealed record WorkspaceDto(Guid SchoolId, string Name, string[] Roles, string[] Permissions);
