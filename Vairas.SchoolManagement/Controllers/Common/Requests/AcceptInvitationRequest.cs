namespace Vairas.SchoolManagement.Controllers.Common.Requests;

/// <summary>Optimistic invitation revision for a first acceptance.</summary>
public sealed record AcceptInvitationRequest(long ExpectedRevision);
