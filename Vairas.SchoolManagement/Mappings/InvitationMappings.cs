namespace Vairas.SchoolManagement.Mappings;

/// <summary>Between the HTTP contract and the business layer.</summary>
public static class InvitationMappings
{
    public static AcceptanceResponse ToResponse(this AcceptanceDto dto)
    {
        return new(
            dto.OperationId,
            dto.SchoolId,
            dto.InvitationId,
            dto.InvitationRevision,
            dto.OperationStatus,
            dto.Outcome,
            dto.LocalApplied,
            dto.ResultMembershipId,
            dto.ResultEnrollmentId
        );
    }

    public static IssueInvitationCommand ToCommand(this IssueInvitationRequest request)
    {
        return new(request.TargetUserId, request.Role, request.CategoryCode);
    }

    public static RevokeInvitationCommand ToCommand(this RevokeInvitationRequest request)
    {
        return new(request.ExpectedRevision, request.Reason);
    }
}
