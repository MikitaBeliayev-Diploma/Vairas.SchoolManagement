namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Revoke a pending invitation with accountable reason.</summary>
public sealed record RevokeInvitationCommand(long ExpectedRevision, string Reason);
