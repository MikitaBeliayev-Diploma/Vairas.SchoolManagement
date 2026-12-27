namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Optimistic invitation revision for a first acceptance.</summary>
public sealed record AcceptInvitationCommand(long ExpectedRevision);
