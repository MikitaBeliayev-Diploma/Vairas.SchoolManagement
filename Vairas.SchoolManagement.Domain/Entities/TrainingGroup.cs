namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class TrainingGroup : ISchoolRow
{
    public required Guid GroupId { get; init; }
    public required Guid SchoolId { get; init; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = "";
    public string? CategoryCode { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public long Revision { get; set; }
    public long MembershipRevision { get; set; }
    public required Guid LastOperationId { get; set; }

    public void Rename(string name, Guid operationId)
    {
        Name = name;
        Revision++;
        LastOperationId = operationId;
    }

    /// <summary>Moves the group to its next revision: its teacher changed.</summary>
    public void MarkChanged(Guid operationId)
    {
        Revision++;
        LastOperationId = operationId;
    }

    /// <summary>Moves the group and its roster to their next revisions: a student joined or left.</summary>
    public void MarkRosterChanged(Guid operationId)
    {
        MembershipRevision++;
        Revision++;
        LastOperationId = operationId;
    }
}
