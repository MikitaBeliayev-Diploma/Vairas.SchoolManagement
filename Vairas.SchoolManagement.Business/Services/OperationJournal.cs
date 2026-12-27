namespace Vairas.SchoolManagement.Business.Services;

public sealed class OperationJournal(IUnitOfWork unitOfWork, IOperationRepository operationRepository)
    : IOperationJournal
{
    public async Task<SchoolOperation?> Replay(
        Guid school,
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

    public SchoolOperation Operation(
        Guid school,
        Guid operation,
        string command,
        string kind,
        Guid target,
        string fingerprint,
        SchoolActor actor,
        DateTimeOffset now,
        long? expected,
        long result
    ) =>
        new()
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
            OutcomeCode = "COMMITTED",
        };

    public async Task Finalize(IUnitOfWorkTransaction transaction, SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Fresh(actor, await unitOfWork.NowAsync(ct));
        await transaction.CommitAsync(ct);
    }
}
