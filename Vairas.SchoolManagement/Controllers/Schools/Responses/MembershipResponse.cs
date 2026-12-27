namespace Vairas.SchoolManagement.Controllers.Schools.Responses;

/// <summary>School-local role; a global profile alone grants no authority.</summary>
public sealed record MembershipResponse(
    Guid MembershipId,
    Guid UserId,
    SchoolRole Role,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    long Revision
);
