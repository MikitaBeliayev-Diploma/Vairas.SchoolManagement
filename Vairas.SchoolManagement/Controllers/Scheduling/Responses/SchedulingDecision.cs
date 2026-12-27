namespace Vairas.SchoolManagement.Controllers.Scheduling.Responses;

/// <summary>Authoritative immutable School decision used by Scheduling reconciliation.</summary>
public sealed record SchedulingDecision(
    Guid SchoolId,
    Guid OperationId,
    long BeforeRevision,
    long AfterRevision,
    string PayloadHash,
    bool LocalApplied,
    string State
);
