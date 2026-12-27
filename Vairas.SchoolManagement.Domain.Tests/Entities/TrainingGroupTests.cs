namespace Vairas.SchoolManagement.Domain.Tests.Entities;

[TestFixture, Category("Unit")]
public sealed class TrainingGroupTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Operation = Guid.NewGuid();

    private static TrainingGroup Group()
    {
        return new TrainingGroup
        {
            GroupId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            Name = "Evening",
            CategoryCode = "B",
            StartedAt = Now,
            Revision = 1,
            MembershipRevision = 1,
            LastOperationId = Guid.NewGuid(),
        };
    }

    [Test]
    public void Renaming_moves_the_group_but_not_its_roster()
    {
        var group = Group();

        group.Rename("Morning", Operation);

        Assert.That(
            (group.Name, group.Revision, group.MembershipRevision, group.LastOperationId),
            Is.EqualTo(("Morning", 2L, 1L, Operation))
        );
    }

    [Test]
    public void A_new_teacher_moves_the_group_but_not_its_roster()
    {
        var group = Group();

        group.MarkChanged(Operation);

        Assert.That((group.Revision, group.MembershipRevision, group.LastOperationId), Is.EqualTo((2L, 1L, Operation)));
    }

    [Test]
    public void A_student_joining_or_leaving_moves_the_group_and_its_roster()
    {
        var group = Group();

        group.MarkRosterChanged(Operation);

        Assert.That((group.Revision, group.MembershipRevision, group.LastOperationId), Is.EqualTo((2L, 2L, Operation)));
    }
}
