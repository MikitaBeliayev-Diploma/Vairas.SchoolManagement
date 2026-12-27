namespace Vairas.SchoolManagement.Business.Events;

/// <summary>An enrollment began: who learns, in which school and for which licence category. The property names and their order are the contract with the readers.</summary>
public sealed record StudentEnrollmentStartedEvent(
    Guid SchoolId,
    Guid EnrollmentId,
    Guid StudentId,
    string DrivingLicenseCategory,
    DateTimeOffset StartedAt
);
