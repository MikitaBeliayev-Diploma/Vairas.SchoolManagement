namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Trusted Learning workload requests current School authority for a resolved user or integration metadata.</summary>
public sealed record CheckLearningAuthorityCommand(
    Guid SchoolId,
    Guid ActorUserId,
    Guid? EnrollmentId = null,
    Guid? TeacherId = null,
    Guid? GroupId = null,
    bool EvidenceRevalidation = false,
    bool LessonInstructor = false
);
