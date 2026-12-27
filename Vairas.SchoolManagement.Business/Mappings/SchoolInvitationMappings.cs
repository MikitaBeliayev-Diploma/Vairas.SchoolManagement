namespace Vairas.SchoolManagement.Business.Mappings;

public static class SchoolInvitationMappings
{
    /// <summary>
    /// A pending invitation past its time reads as expired. An accepted one is completed only when the operation
    /// that accepted it is committed.
    /// </summary>
    public static InvitationDto ToDto(this SchoolInvitation invitation, OperationStatus? outcome, DateTimeOffset now)
    {
        return new(
            invitation.InvitationId,
            invitation.SchoolId,
            invitation.TargetUserId,
            invitation.Role,
            invitation.CategoryCode,
            invitation.Revision,
            invitation.CreatedAt,
            invitation.ExpiresAt,
            invitation.Status,
            invitation.Status == InvitationStatus.Pending && invitation.ExpiresAt <= now
                ? "Expired"
                : invitation.Status.ToString(),
            invitation.Status != InvitationStatus.Accepted ? "NotAccepted"
                : outcome == OperationStatus.Committed ? "Completed"
                : "PendingActivation",
            invitation.AcceptedAt,
            invitation.RevokedAt,
            invitation.AcceptedOperationId,
            invitation.ResultMembershipId,
            invitation.ResultEnrollmentId
        );
    }
}
