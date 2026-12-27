namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Group metadata. MembershipVersion selects a retained roster basis.</summary>
public sealed record GroupDto(
    Guid GroupId,
    Guid SchoolId,
    Guid? BranchId,
    string Name,
    string? CategoryCode,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    long Revision,
    long MembershipVersion
);
