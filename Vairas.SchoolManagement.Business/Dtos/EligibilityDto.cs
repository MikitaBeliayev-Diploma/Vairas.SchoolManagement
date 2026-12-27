namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Local eligibility, not a reservation or a reusable authorization permit.</summary>
public sealed record EligibilityDto(
    Guid EnrollmentId,
    Guid SchoolId,
    Guid StudentId,
    bool Active,
    string Category,
    long Version,
    bool TeacherAllowed
);
