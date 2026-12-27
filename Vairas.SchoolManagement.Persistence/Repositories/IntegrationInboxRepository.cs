namespace Vairas.SchoolManagement.Persistence.Repositories;

public sealed class IntegrationInboxRepository(SchoolDbContext db) : IIntegrationInboxRepository
{
    public Task<SchoolIntegrationInbox?> FindAsync(Guid eventId, CancellationToken ct)
    {
        return db.IntegrationInbox.SingleOrDefaultAsync(x => x.EventId == eventId, ct);
    }

    public void Add(SchoolIntegrationInbox message)
    {
        db.IntegrationInbox.Add(message);
    }
}
