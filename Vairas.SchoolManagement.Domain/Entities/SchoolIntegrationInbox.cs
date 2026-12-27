namespace Vairas.SchoolManagement.Domain.Entities;

/// <summary>Processed external integration event. Global (not school-scoped) so redelivery is idempotent across schools.</summary>
public sealed class SchoolIntegrationInbox
{
    public required Guid EventId { get; init; }
    public string Producer { get; set; } = "";
    public string EventType { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public string Outcome { get; set; } = "";
    public int ReviewsRaised { get; set; }
    public DateTimeOffset ProcessedAt { get; set; }
}
