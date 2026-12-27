namespace Vairas.SchoolManagement.Controllers.Schools.Requests;

/// <summary>Change only a group's display name.</summary>
public sealed record RenameRequest(long ExpectedRevision, string Name);
