namespace Vairas.SchoolManagement.Controllers.Invitations.Requests;

/// <summary>Issue a target-bound invitation; server controls expiry and issuer.</summary>
public sealed record IssueInvitationRequest(Guid TargetUserId, SchoolRole Role, string? CategoryCode = null);
