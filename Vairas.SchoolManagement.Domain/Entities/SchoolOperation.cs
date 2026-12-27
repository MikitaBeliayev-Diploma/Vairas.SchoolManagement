namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class SchoolOperation : ISchoolRow
{
    public required Guid OperationId { get; init; }
    public required Guid SchoolId { get; init; }
    public string CommandName { get; set; } = "";
    public string TargetKind { get; set; } = "";
    public required Guid TargetId { get; init; }
    public long? ExpectedRevision { get; set; }
    public long? ResultingRevision { get; set; }
    public bool CoordinationRequired { get; set; }
    public long? ExpectedSchoolRevision { get; set; }
    public long? ResultingSchoolRevision { get; set; }
    public required Guid ActorUserId { get; init; }
    public OperationChannel Channel { get; set; }
    public OperationStatus Status { get; set; }
    public string RequestFingerprint { get; set; } = "";
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public string? Reason { get; set; }
    public string? OutcomeCode { get; set; }
    public string AuthorityBasis { get; set; } = "";
    public Guid? ConfirmationId { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }

    public void Commit(DateTimeOffset now)
    {
        Status = OperationStatus.Committed;
        ResolvedAt = now;
        OutcomeCode = OperationOutcomes.Committed;
    }

    public void Reject(string outcomeCode, DateTimeOffset now)
    {
        Status = OperationStatus.Rejected;
        ResolvedAt = now;
        OutcomeCode = outcomeCode;
    }

    /// <summary>The change is applied here and the school has its new revision; Scheduling has not committed yet.</summary>
    public void AwaitCommit(long schoolRevision)
    {
        Status = OperationStatus.ReconciliationPending;
        ResultingSchoolRevision = schoolRevision;
    }

    /// <summary>An operator asked to withdraw the change; Scheduling has not confirmed the withdrawal yet.</summary>
    public void AwaitAbort()
    {
        Status = OperationStatus.ReconciliationPending;
        OutcomeCode = OperationOutcomes.OperatorAbortRequested;
    }
}
