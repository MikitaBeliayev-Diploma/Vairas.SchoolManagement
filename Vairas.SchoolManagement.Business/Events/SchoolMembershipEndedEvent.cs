namespace Vairas.SchoolManagement.Business.Events;

/// <summary>A person stopped being a member of the school in one role. The property names and their order are the contract with the readers.</summary>
public sealed record SchoolMembershipEndedEvent(
    Guid SchoolId,
    Guid MembershipId,
    Guid UserId,
    string Role,
    DateTimeOffset EndedAt
);
