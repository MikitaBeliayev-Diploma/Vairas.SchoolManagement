namespace Vairas.SchoolManagement.Business;

/// <summary>Retained canonical roster identity pair.</summary>
public sealed record SchedulingParticipant(Guid EnrollmentId, Guid StudentId);
