namespace Vairas.SchoolManagement.Controllers.Common.Requests;

/// <summary>Group/programme association requires Learning and Scheduling validation.</summary>
public sealed record GroupAssignmentRequest(Guid GroupId, Guid ProgramVersionId, long ExpectedRevision);
