namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class StudentGroupMembership : ISchoolRow
{
    public required Guid MembershipId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid EnrollmentId { get; init; }
    public required Guid GroupId { get; init; }
    public DateTimeOffset JoinedAt { get; set; }
    public DateTimeOffset? LeftAt { get; set; }
    public required Guid AssociationProgramVersionId { get; init; }
    public DateTimeOffset AssociationVerifiedAt { get; set; }
    public long Revision { get; set; }
    public required Guid LastOperationId { get; set; }

    public void Leave(DateTimeOffset now, Guid operationId)
    {
        LeftAt = now;
        Revision++;
        LastOperationId = operationId;
    }
}
