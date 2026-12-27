namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Current tenant/branch/actor and exact teacher-membership basis; never a booking permit.</summary>
public sealed record VehicleAuthorityDto(
    bool Allowed,
    Guid SchoolId,
    Guid? BranchId,
    Guid? ActorUserId,
    Guid? TeacherId,
    Guid? SchoolMembershipId,
    Guid? TeacherUserId,
    long SchoolRevision,
    long? BranchRevision,
    long? MembershipRevision,
    DateTimeOffset ValidUntil
);
