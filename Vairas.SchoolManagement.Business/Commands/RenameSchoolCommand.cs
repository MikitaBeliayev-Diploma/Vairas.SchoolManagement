namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Change only a group's display name.</summary>
public sealed record RenameSchoolCommand(long ExpectedRevision, string Name);
