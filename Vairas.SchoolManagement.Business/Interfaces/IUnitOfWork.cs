namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>One database transaction across the repositories. Only one is open at a time.</summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Opens a transaction that sees only the rows of the school. A writing transaction also waits for the other
    /// writers of the same school, so two commands of one school never run at the same time.
    /// </summary>
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(Guid schoolId, bool write, CancellationToken ct);

    /// <summary>
    /// Opens a transaction for the rows that belong to no school: the events of other services that were already
    /// processed. It sees no row of any school.
    /// </summary>
    Task<IUnitOfWorkTransaction> BeginSharedTransactionAsync(bool write, CancellationToken ct);

    /// <summary>
    /// The clock of the database, read inside the open transaction. In a writing transaction it is never earlier
    /// than the last recorded command of the school.
    /// </summary>
    Task<DateTimeOffset> NowAsync(CancellationToken ct);
}
