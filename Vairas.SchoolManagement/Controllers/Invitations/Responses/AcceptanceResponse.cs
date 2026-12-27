namespace Vairas.SchoolManagement.Controllers.Invitations.Responses;

/// <summary>Canonical result of accepting one invitation.</summary>
public sealed record AcceptanceResponse(
    Guid OperationId,
    Guid SchoolId,
    Guid InvitationId,
    long InvitationRevision,
    OperationStatus OperationStatus,
    string Outcome,
    bool LocalApplied,
    Guid? ResultMembershipId,
    Guid? ResultEnrollmentId
);
