namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class MembershipPermissionGrant : ISchoolRow
{
    public required Guid GrantId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid MembershipId { get; init; }
    public Permission Permission { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public required Guid GrantedOperationId { get; init; }
    public Guid? EndedOperationId { get; set; }

    public void End(DateTimeOffset now, Guid operationId)
    {
        EndedAt = now;
        EndedOperationId = operationId;
    }
}
