namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class SchoolCoordination : ISchoolRow
{
    public required Guid OperationId { get; init; }
    public required Guid SchoolId { get; init; }
    public string Fingerprint { get; set; } = "";
    public string CommandJson { get; set; } = "";
    public string TransitionJson { get; set; } = "";
    public string PayloadHash { get; set; } = "";
    public string State { get; set; } = CoordinationStates.Pending;
    public long BeforeRevision { get; set; }
    public long AfterRevision { get; set; }
    public DateTimeOffset EffectiveFrom { get; set; }
    public required Guid ActorUserId { get; init; }
    public required Guid ResultId { get; init; }
    public Guid? LeaseId { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }

    /// <summary>The transition is saved once, with the hash Scheduling is asked to confirm.</summary>
    public void SaveTransition(string transitionJson, string payloadHash)
    {
        TransitionJson = transitionJson;
        PayloadHash = payloadHash;
    }

    /// <summary>The change is applied in this service and waits for Scheduling to commit its part.</summary>
    public void MarkApplied()
    {
        State = CoordinationStates.LocalApplied;
    }

    public void Commit()
    {
        State = CoordinationStates.Committed;
    }

    /// <summary>Scheduling holds a prepared transition, so the change is withdrawn there first.</summary>
    public void RequestAbort()
    {
        State = CoordinationStates.AbortPending;
    }

    public void Abort()
    {
        State = CoordinationStates.Aborted;
    }
}
