namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Retained canonical roster identity pair.</summary>
public sealed record SchedulingParticipantDto(Guid EnrollmentId, Guid StudentId);
