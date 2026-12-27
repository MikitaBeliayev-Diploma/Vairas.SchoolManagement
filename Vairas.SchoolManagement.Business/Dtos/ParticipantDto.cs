namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>A retained enrollment/student pair for a complete requested interval.</summary>
public sealed record ParticipantDto(Guid EnrollmentId, Guid StudentId);
