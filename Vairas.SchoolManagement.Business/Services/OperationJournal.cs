namespace Vairas.SchoolManagement.Business.Services;

public sealed class OperationJournal(IUnitOfWork unitOfWork, IOperationRepository operationRepository)
    : IOperationJournal
{
    /// <summary>The row of this command if it was already carried out. The same key with another request is refused.</summary>
    public async Task<SchoolOperation?> FindReplayAsync(
        Guid operation,
        string fingerprint,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(operation);
        var prior = await operationRepository.FindAsync(operation, ct);
        if (prior is not null)
        {
            SchoolRules.Replay(prior, fingerprint, actor.UserId);
        }

        return prior;
    }

    /// <summary>Adds the row of a command that was carried out, to be saved with the changes it made.</summary>
    public SchoolOperation Record(
        Guid school,
        Guid operation,
        string command,
        string kind,
        Guid target,
        string fingerprint,
        SchoolActor actor,
        DateTimeOffset now,
        long? expected,
        long result,
        string? reason = null
    )
    {
        var row = new SchoolOperation
        {
            SchoolId = school,
            OperationId = operation,
            CommandName = command,
            TargetKind = kind,
            TargetId = target,
            RequestFingerprint = fingerprint,
            ActorUserId = actor.UserId,
            Channel = OperationChannel.Web,
            Status = OperationStatus.Committed,
            RequestedAt = now,
            ResolvedAt = now,
            ExpectedRevision = expected,
            ResultingRevision = result,
            AuthorityBasis = "current school authority",
            OutcomeCode = OperationOutcomes.Committed,
            Reason = reason,
        };
        operationRepository.Add(row);
        return row;
    }

    /// <summary>Commits the command, unless the admission of the actor ran out while it was carried out.</summary>
    public async Task CommitAsync(IUnitOfWorkTransaction transaction, SchoolActor actor, CancellationToken ct)
    {
        CommandRules.Fresh(actor, await unitOfWork.NowAsync(ct));
        await transaction.CommitAsync(ct);
    }
}
