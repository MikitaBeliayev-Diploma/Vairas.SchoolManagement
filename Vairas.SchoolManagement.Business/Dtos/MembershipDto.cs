namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>School-local role; a global profile alone grants no authority.</summary>
public sealed record MembershipDto(
    Guid MembershipId,
    Guid UserId,
    SchoolRole Role,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    long Revision
);
