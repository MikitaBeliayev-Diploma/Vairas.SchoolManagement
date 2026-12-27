namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>School resources and current enrollment/student pairs; vehicle eligibility remains external.</summary>
public sealed record LearningPlanningResourcesDto(
    Guid SchoolId,
    string Category,
    Guid BranchId,
    Guid[] TeacherIds,
    LearningParticipantDto[] Participants,
    DateTimeOffset ValidUntil
);
