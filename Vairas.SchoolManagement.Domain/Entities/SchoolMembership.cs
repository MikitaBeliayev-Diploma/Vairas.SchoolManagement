namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class SchoolMembership : ISchoolRow
{
    public required Guid MembershipId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid UserId { get; init; }
    public SchoolRole Role { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public long Revision { get; set; }
    public required Guid LastOperationId { get; set; }

    public void End(DateTimeOffset now, Guid operationId)
    {
        EndedAt = now;
        Revision++;
        LastOperationId = operationId;
    }
}
