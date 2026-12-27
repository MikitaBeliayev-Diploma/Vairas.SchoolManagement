namespace Vairas.SchoolManagement.Business.Events;

/// <summary>An enrollment ended without completion; the reason is the status it ended in. The property names and their order are the contract with the readers.</summary>
public sealed record StudentEnrollmentEndedEvent(
    Guid SchoolId,
    Guid EnrollmentId,
    string EndReason,
    DateTimeOffset EndedAt
);
