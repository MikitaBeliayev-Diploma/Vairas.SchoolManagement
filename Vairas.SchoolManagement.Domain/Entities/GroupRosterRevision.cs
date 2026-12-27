namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class GroupRosterRevision : ISchoolRow
{
    public required Guid GroupId { get; init; }
    public required Guid SchoolId { get; init; }
    public long MembershipRevision { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public required Guid OperationId { get; init; }
}
