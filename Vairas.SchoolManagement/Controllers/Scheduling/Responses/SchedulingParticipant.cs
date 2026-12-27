namespace Vairas.SchoolManagement.Controllers.Scheduling.Responses;

/// <summary>Retained canonical roster identity pair.</summary>
public sealed record SchedulingParticipant(Guid EnrollmentId, Guid StudentId);
