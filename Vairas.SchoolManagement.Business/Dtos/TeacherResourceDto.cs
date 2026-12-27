namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>A teacher role identifier authorized for this school's resource selection.</summary>
public sealed record TeacherResourceDto(Guid TeacherId, Guid UserId);
