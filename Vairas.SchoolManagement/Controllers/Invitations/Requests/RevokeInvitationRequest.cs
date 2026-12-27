namespace Vairas.SchoolManagement.Controllers.Invitations.Requests;

/// <summary>Revoke a pending invitation with accountable reason.</summary>
public sealed record RevokeInvitationRequest(long ExpectedRevision, string Reason);
