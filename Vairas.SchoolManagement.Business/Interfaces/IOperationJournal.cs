namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The journal of commands: one row per Idempotency-Key, replayed when the same command comes again.</summary>
public interface IOperationJournal
{
    Task<SchoolOperation?> Replay(
        Guid school,
        Guid operation,
        string fingerprint,
        SchoolActor actor,
        CancellationToken ct
    );

    SchoolOperation Operation(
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
    );

    Task Finalize(IUnitOfWorkTransaction transaction, SchoolActor actor, CancellationToken ct);
}
