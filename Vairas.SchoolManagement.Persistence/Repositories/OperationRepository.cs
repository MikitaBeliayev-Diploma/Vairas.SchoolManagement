namespace Vairas.SchoolManagement.Persistence.Repositories;

public sealed class OperationRepository(SchoolDbContext db) : IOperationRepository
{
    public Task<SchoolOperation?> FindAsync(Guid operationId, CancellationToken ct)
    {
        return db.OfSchool<SchoolOperation>().SingleOrDefaultAsync(x => x.OperationId == operationId, ct);
    }

    public async Task<IReadOnlyList<SchoolOperation>> ListByIdsAsync(
        IReadOnlyCollection<Guid> operationIds,
        CancellationToken ct
    )
    {
        return await db.OfSchool<SchoolOperation>().Where(x => operationIds.Contains(x.OperationId)).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<SchoolOperation>> ListPendingCoordinationAsync(CancellationToken ct)
    {
        return await db.OfSchool<SchoolOperation>()
            .Where(x =>
                x.CoordinationRequired
                && (x.Status == OperationStatus.Pending || x.Status == OperationStatus.ReconciliationPending)
            )
            .ToArrayAsync(ct);
    }

    public Task<SchoolCoordination?> FindCoordinationAsync(Guid operationId, CancellationToken ct)
    {
        return db.OfSchool<SchoolCoordination>().SingleOrDefaultAsync(x => x.OperationId == operationId, ct);
    }

    public Task<SchoolCoordination?> FindAppliedCoordinationAsync(long schoolRevision, CancellationToken ct)
    {
        return db.OfSchool<SchoolCoordination>()
            .SingleOrDefaultAsync(
                x =>
                    x.AfterRevision == schoolRevision
                    && (x.State == CoordinationStates.LocalApplied || x.State == CoordinationStates.Committed),
                ct
            );
    }

    /// <summary>The function runs with the rights of its owner, so it can read the rows of every school.</summary>
    public async Task<IReadOnlyList<(Guid SchoolId, Guid OperationId)>> ListPendingCoordinationOfAllSchoolsAsync(
        CancellationToken ct
    )
    {
        var rows = await db
            .Database.SqlQueryRaw<PendingCoordination>(
                """SELECT school_id AS "School",operation_id AS "Operation" FROM public.school_pending_coordination() LIMIT 100"""
            )
            .ToArrayAsync(ct);
        return rows.Select(x => (x.School, x.Operation)).ToArray();
    }

    private sealed record PendingCoordination(Guid School, Guid Operation);

    public void Add(SchoolOperation operation)
    {
        db.SchoolOperations.Add(operation);
    }

    public void Add(SchoolCoordination coordination)
    {
        db.SchoolCoordinations.Add(coordination);
    }
}
