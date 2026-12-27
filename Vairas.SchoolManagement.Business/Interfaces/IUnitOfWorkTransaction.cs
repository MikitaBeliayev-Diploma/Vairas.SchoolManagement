namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Rolls back on disposal unless it was committed. What was read inside it is not changed afterwards.</summary>
public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    /// <summary>Saves the pending changes and commits.</summary>
    Task CommitAsync(CancellationToken ct);
}
