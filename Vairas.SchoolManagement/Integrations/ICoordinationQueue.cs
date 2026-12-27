namespace Vairas.SchoolManagement.Integrations;

public interface ICoordinationQueue
{
    Task<IReadOnlyList<(Guid School, Guid Operation)>> PendingAsync(CancellationToken ct);
}
