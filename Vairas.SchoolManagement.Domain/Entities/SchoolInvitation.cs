namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class SchoolInvitation : ISchoolRow
{
    public required Guid InvitationId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid TargetUserId { get; init; }
    public SchoolRole Role { get; set; }
    public string? CategoryCode { get; set; }
    public Guid? IssuerMembershipId { get; set; }
    public InvitationStatus Status { get; set; }
    public long Revision { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public required Guid IssuedOperationId { get; init; }
    public Guid? AcceptedOperationId { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public Guid? ResultMembershipId { get; set; }
    public Guid? ResultEnrollmentId { get; set; }
    public Guid? RevokedOperationId { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>An accepted invitation names the membership it produced and, for a student, the enrollment.</summary>
    public void Accept(Guid membershipId, Guid? enrollmentId, DateTimeOffset now, Guid operationId)
    {
        Status = InvitationStatus.Accepted;
        Revision++;
        AcceptedAt = now;
        AcceptedOperationId = operationId;
        ResultMembershipId = membershipId;
        ResultEnrollmentId = enrollmentId;
    }

    public void Revoke(DateTimeOffset now, Guid operationId)
    {
        Status = InvitationStatus.Revoked;
        Revision++;
        RevokedAt = now;
        RevokedOperationId = operationId;
    }
}
