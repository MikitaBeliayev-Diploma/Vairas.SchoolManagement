namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Authoritative immutable School decision used by Scheduling reconciliation.</summary>
public sealed record SchedulingDecisionDto(
    Guid SchoolId,
    Guid OperationId,
    long BeforeRevision,
    long AfterRevision,
    string PayloadHash,
    bool LocalApplied,
    string State
);
