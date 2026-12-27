namespace Vairas.SchoolManagement.Mappings;

/// <summary>Between the HTTP contract and the business layer.</summary>
public static class InternalMappings
{
    public static EligibilityResponse ToResponse(this EligibilityDto dto)
    {
        return new(
            dto.EnrollmentId,
            dto.SchoolId,
            dto.StudentId,
            dto.Active,
            dto.Category,
            dto.Version,
            dto.TeacherAllowed
        );
    }

    public static ParticipantResponse ToResponse(this ParticipantDto dto)
    {
        return new(dto.EnrollmentId, dto.StudentId);
    }

    public static ParticipantsResponse ToResponse(this ParticipantsDto dto)
    {
        return new(
            dto.GroupId,
            dto.SchoolId,
            dto.MembershipVersion,
            dto.Participants.Select(x => x.ToResponse()).ToArray()
        );
    }

    public static CheckSchoolAuthorityCommand ToCommand(this SchoolAuthorityRequest request)
    {
        return new(
            request.ActorUserId,
            request.TargetUserId,
            request.SchoolId,
            request.InvitationId,
            request.Role,
            request.Bootstrap
        );
    }

    public static SchoolAuthorityResponse ToResponse(this SchoolAuthorityDto dto)
    {
        return new(
            dto.Allowed,
            dto.ActorUserId,
            dto.TargetUserId,
            dto.SchoolId,
            dto.InvitationId,
            dto.Role,
            dto.Bootstrap,
            dto.AuthorityBasis,
            dto.ValidUntil,
            dto.IssuerUserId
        );
    }

    public static CheckVehicleAuthorityCommand ToCommand(this VehicleAuthorityRequest request)
    {
        return new(
            request.SchoolId,
            request.BranchId,
            request.ActorUserId,
            request.TeacherId,
            request.SchoolMembershipId
        );
    }

    public static VehicleAuthorityResponse ToResponse(this VehicleAuthorityDto dto)
    {
        return new(
            dto.Allowed,
            dto.SchoolId,
            dto.BranchId,
            dto.ActorUserId,
            dto.TeacherId,
            dto.SchoolMembershipId,
            dto.TeacherUserId,
            dto.SchoolRevision,
            dto.BranchRevision,
            dto.MembershipRevision,
            dto.ValidUntil
        );
    }
}
