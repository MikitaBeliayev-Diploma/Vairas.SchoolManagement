namespace Vairas.SchoolManagement.Domain.Tests.Entities;

[TestFixture, Category("Unit")]
public sealed class SchoolTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Operation = Guid.NewGuid();

    private static School School()
    {
        return new School
        {
            SchoolId = Guid.NewGuid(),
            Name = "School",
            Status = SchoolStatus.Active,
            Revision = 1,
            CreatedAt = Now.AddDays(-1),
            UpdatedAt = Now.AddDays(-1),
        };
    }

    [Test]
    public void Renaming_moves_the_school_to_its_next_revision()
    {
        var school = School();

        school.Rename("Renamed", Now);

        Assert.That((school.Name, school.Revision, school.UpdatedAt), Is.EqualTo(("Renamed", 2L, Now)));
    }

    [Test]
    public void A_status_change_leaves_the_revision_to_the_coordinated_change()
    {
        var school = School();

        school.ChangeStatus(SchoolStatus.Inactive);
        Assert.That((school.Status, school.Revision), Is.EqualTo((SchoolStatus.Inactive, 1L)));

        school.AdvanceTo(5, Now);
        Assert.That((school.Revision, school.UpdatedAt), Is.EqualTo((5L, Now)));
    }
}
