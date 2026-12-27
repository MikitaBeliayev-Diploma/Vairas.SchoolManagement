namespace Vairas.SchoolManagement.Controllers.Internal.Responses;

/// <summary>A retained enrollment/student pair for a complete requested interval.</summary>
public sealed record ParticipantResponse(Guid EnrollmentId, Guid StudentId);
