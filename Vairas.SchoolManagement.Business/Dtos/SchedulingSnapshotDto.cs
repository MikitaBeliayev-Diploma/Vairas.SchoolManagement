namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Finite current authorization and exact participant basis.</summary>
public sealed record SchedulingSnapshotDto(
    Guid SchoolId,
    long SchoolRevision,
    Guid ActingUserId,
    Guid TeacherId,
    Guid BranchId,
    bool Allowed,
    bool Administrator,
    bool RuleOwner,
    bool CanCorrect,
    bool TeacherAssessor,
    bool TeacherMember,
    Guid? EnrollmentId,
    Guid? StudentId,
    Guid? GroupId,
    long? MembershipRevision,
    string Category,
    SchedulingParticipantDto[] Participants,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    DateTimeOffset ValidUntil
);
