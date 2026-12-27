namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The journal of commands and the coordinated changes that wait for Scheduling.</summary>
public interface IOperationRepository
{
    Task<SchoolOperation?> FindAsync(Guid operationId, CancellationToken ct);

    Task<IReadOnlyList<SchoolOperation>> ListByIdsAsync(IReadOnlyCollection<Guid> operationIds, CancellationToken ct);

    /// <summary>
    /// The changes of the school that still wait for Scheduling. While there is one, no other change of the school
    /// starts.
    /// </summary>
    Task<IReadOnlyList<SchoolOperation>> ListPendingCoordinationAsync(CancellationToken ct);

    Task<SchoolCoordination?> FindCoordinationAsync(Guid operationId, CancellationToken ct);

    /// <summary>The applied change that brought the school to that revision.</summary>
    Task<SchoolCoordination?> FindAppliedCoordinationAsync(long schoolRevision, CancellationToken ct);

    /// <summary>
    /// The changes of every school that still wait for Scheduling, a hundred at most. It is asked outside a
    /// transaction by the worker that resumes them.
    /// </summary>
    Task<IReadOnlyList<(Guid SchoolId, Guid OperationId)>> ListPendingCoordinationOfAllSchoolsAsync(
        CancellationToken ct
    );

    void Add(SchoolOperation operation);

    void Add(SchoolCoordination coordination);
}
