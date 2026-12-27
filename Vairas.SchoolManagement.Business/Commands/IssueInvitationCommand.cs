namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Issue a target-bound invitation; server controls expiry and issuer.</summary>
public sealed record IssueInvitationCommand(Guid TargetUserId, SchoolRole Role, string? CategoryCode = null);
