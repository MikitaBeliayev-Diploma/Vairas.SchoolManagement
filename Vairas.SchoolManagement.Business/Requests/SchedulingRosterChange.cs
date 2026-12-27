namespace Vairas.SchoolManagement.Business.Requests;

/// <summary>Complete future roster under its new immutable revision.</summary>
public sealed record SchedulingRosterChange(
    Guid LessonId,
    int ExpectedRevision,
    long MembershipRevision,
    SchedulingParticipantDto[] Participants
);
