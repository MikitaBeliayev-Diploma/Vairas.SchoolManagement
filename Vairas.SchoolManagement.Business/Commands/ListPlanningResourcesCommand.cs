namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Finite School-owned metadata for Learning's demand builder. It is not a reservation.</summary>
public sealed record ListPlanningResourcesCommand(
    Guid SchoolId,
    Guid ActorUserId,
    Guid? EnrollmentId,
    Guid? GroupId,
    Guid TeacherId
);
