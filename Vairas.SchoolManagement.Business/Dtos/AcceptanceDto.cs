namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Canonical result of accepting one invitation.</summary>
public sealed record AcceptanceDto(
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
