namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class School : ISchoolRow
{
    public required Guid SchoolId { get; init; }
    public string Name { get; set; } = "";
    public SchoolStatus Status { get; set; }
    public long Revision { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public void Rename(string name, DateTimeOffset now)
    {
        Name = name;
        Revision++;
        UpdatedAt = now;
    }

    /// <summary>The revision does not move here: a coordinated change moves it once, with <see cref="AdvanceTo"/>.</summary>
    public void ChangeStatus(SchoolStatus status)
    {
        Status = status;
    }

    /// <summary>Gives the school the revision a coordinated change planned for it.</summary>
    public void AdvanceTo(long revision, DateTimeOffset now)
    {
        Revision = revision;
        UpdatedAt = now;
    }
}
