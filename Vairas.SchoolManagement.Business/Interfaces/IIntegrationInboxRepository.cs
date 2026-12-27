namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The events of other services that were already processed. It belongs to no school.</summary>
public interface IIntegrationInboxRepository
{
    Task<SchoolIntegrationInbox?> FindAsync(Guid eventId, CancellationToken ct);

    void Add(SchoolIntegrationInbox message);
}
