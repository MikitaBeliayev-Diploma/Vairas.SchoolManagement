namespace Vairas.SchoolManagement.Mappings;

/// <summary>Between the HTTP contract and the business layer.</summary>
public static class CommonMappings
{
    public static AcceptInvitationCommand ToCommand(this AcceptInvitationRequest request)
    {
        return new(request.ExpectedRevision);
    }

    public static EnrollmentResponse ToResponse(this EnrollmentDto dto)
    {
        return new(
            dto.EnrollmentId,
            dto.SchoolId,
            dto.StudentId,
            dto.LicenseCategory,
            dto.Status,
            dto.Version,
            dto.StartedAt,
            dto.EndedAt,
            dto.GroupId,
            dto.ProgramVersionId,
            dto.StudentName
        );
    }

    public static InvitationListResponse ToResponse(this InvitationListDto dto)
    {
        return new(dto.Items.Select(x => x.ToResponse()).ToArray(), dto.NextCursor, dto.ServerTime);
    }

    public static InvitationResponse ToResponse(this InvitationDto dto)
    {
        return new(
            dto.InvitationId,
            dto.SchoolId,
            dto.TargetUserId,
            dto.Role,
            dto.CategoryCode,
            dto.Revision,
            dto.CreatedAt,
            dto.ExpiresAt,
            dto.Status,
            dto.EffectiveStatus,
            dto.AcceptanceState,
            dto.AcceptedAt,
            dto.RevokedAt,
            dto.AcceptedOperationId,
            dto.ResultMembershipId,
            dto.ResultEnrollmentId
        );
    }

    public static MutationResponse<TResponse> ToResponse<TDto, TResponse>(
        this MutationDto<TDto> dto,
        Func<TDto, TResponse> map
    )
    {
        return new(dto.OperationId, map(dto.Resource), dto.Replayed);
    }

    public static SchoolChangeResponse ToResponse(this SchoolChangeDto dto)
    {
        return new(dto.OperationId, dto.SchoolId, dto.State, dto.ResultId, dto.SchoolRevision);
    }
}
