namespace Vairas.SchoolManagement.Mappings;

/// <summary>Between the HTTP contract and the business layer.</summary>
public static class MembershipReviewMappings
{
    public static MembershipReviewResponse ToResponse(this MembershipReviewDto dto)
    {
        return new(
            dto.ReviewId,
            dto.SchoolId,
            dto.TargetKind,
            dto.TargetId,
            dto.ReasonCode,
            dto.SubjectRole,
            dto.SubjectUserId,
            dto.SourceEventId,
            dto.RaisedAt,
            dto.ResolvedAt,
            dto.ResolvedByUserId,
            dto.ResolutionNote
        );
    }

    public static RaiseIdentityHoldCommand ToCommand(this RaiseIdentityHoldRequest request)
    {
        return new(request.Reason);
    }

    public static ResolveMembershipReviewCommand ToCommand(this ResolveMembershipReviewRequest request)
    {
        return new(request.Note);
    }
}
