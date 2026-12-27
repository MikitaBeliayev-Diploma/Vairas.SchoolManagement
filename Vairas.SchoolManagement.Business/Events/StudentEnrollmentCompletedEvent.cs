namespace Vairas.SchoolManagement.Business.Events;

/// <summary>An enrollment ended with the training completed. The property names and their order are the contract with the readers.</summary>
public sealed record StudentEnrollmentCompletedEvent(Guid SchoolId, Guid EnrollmentId, DateTimeOffset CompletedAt);
