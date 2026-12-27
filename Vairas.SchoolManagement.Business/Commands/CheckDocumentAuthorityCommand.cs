namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Trusted document workload requests an exact current human scope.</summary>
public sealed record CheckDocumentAuthorityCommand(
    Guid SchoolId,
    Guid ActorUserId,
    Guid? EnrollmentId,
    Guid? TeacherId
);
