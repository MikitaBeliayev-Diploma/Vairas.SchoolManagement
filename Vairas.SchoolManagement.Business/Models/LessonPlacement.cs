namespace Vairas.SchoolManagement.Business.Models;

/// <summary>Exact owner-scoped allocation for a finite School authorization decision.</summary>
public sealed record LessonPlacement(
    Guid SchoolId,
    Guid BranchId,
    Guid TeacherId,
    string Category,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    Guid? EnrollmentId = null,
    Guid? StudentId = null,
    Guid? VehicleId = null,
    Guid? GroupId = null
);
