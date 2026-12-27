namespace Vairas.SchoolManagement.Controllers.Documents.Requests;

/// <summary>Trusted document workload requests an exact current human scope.</summary>
public sealed record DocumentAuthorityRequest(Guid SchoolId, Guid ActorUserId, Guid? EnrollmentId, Guid? TeacherId);
