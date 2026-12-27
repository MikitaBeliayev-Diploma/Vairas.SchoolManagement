namespace Vairas.SchoolManagement.Controllers.Schools.Responses;

/// <summary>A teacher role identifier authorized for this school's resource selection.</summary>
public sealed record TeacherResourceResponse(Guid TeacherId, Guid UserId);
