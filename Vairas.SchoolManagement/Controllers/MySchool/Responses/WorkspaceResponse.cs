namespace Vairas.SchoolManagement.Controllers.MySchool.Responses;

/// <summary>Current school membership context for the authenticated user.</summary>
public sealed record WorkspaceResponse(Guid SchoolId, string Name, string[] Roles, string[] Permissions);
