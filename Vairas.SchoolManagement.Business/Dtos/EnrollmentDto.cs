namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>One school-specific enrollment; no learning hours or programme ownership. StudentName is filled only in the
/// school-wide list for a current administrator of the school, and only when User Management answers.</summary>
public sealed record EnrollmentDto(
    Guid EnrollmentId,
    Guid SchoolId,
    Guid StudentId,
    string LicenseCategory,
    EnrollmentStatus Status,
    long Version,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    Guid? GroupId = null,
    Guid? ProgramVersionId = null,
    string? StudentName = null
);
