namespace Vairas.SchoolManagement.Controllers.Internal.Responses;

/// <summary>Local eligibility, not a reservation or a reusable authorization permit.</summary>
public sealed record EligibilityResponse(
    Guid EnrollmentId,
    Guid SchoolId,
    Guid StudentId,
    bool Active,
    string Category,
    long Version,
    bool TeacherAllowed
);
