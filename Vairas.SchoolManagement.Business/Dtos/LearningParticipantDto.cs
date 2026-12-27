namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>One school-owned enrollment/student association.</summary>
public sealed record LearningParticipantDto(Guid EnrollmentId, Guid StudentId);
