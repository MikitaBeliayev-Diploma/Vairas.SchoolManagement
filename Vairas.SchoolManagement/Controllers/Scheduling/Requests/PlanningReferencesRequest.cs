namespace Vairas.SchoolManagement.Controllers.Scheduling.Requests;

/// <summary>Ask whether every resource a scheduling draft names belongs to the administrator's school.</summary>
public sealed record PlanningReferencesRequest(
    Guid SchoolId,
    Guid ActorUserId,
    Guid[]? EnrollmentIds,
    Guid[]? GroupIds,
    Guid[]? TeacherIds
);
