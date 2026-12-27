namespace Vairas.SchoolManagement.Domain.Tests.Entities;

[TestFixture, Category("Unit")]
public sealed class BranchTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Operation = Guid.NewGuid();

    private static Branch Branch()
    {
        return new Branch
        {
            BranchId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            Name = "Centre",
            City = "Vilnius",
            Status = SchoolStatus.Active,
            Revision = 1,
            LastOperationId = Guid.NewGuid(),
        };
    }

    [Test]
    public void A_change_replaces_every_described_field_and_names_its_operation()
    {
        var branch = Branch();

        branch.Change("North", "Street 1", null, "01100", "LT", Operation);

        Assert.Multiple(() =>
        {
            Assert.That(
                (branch.Name, branch.AddressLine, branch.City, branch.PostalCode, branch.CountryCode),
                Is.EqualTo(("North", "Street 1", (string?)null, "01100", "LT"))
            );
            Assert.That((branch.Revision, branch.LastOperationId), Is.EqualTo((2L, Operation)));
        });
    }

    [Test]
    public void A_status_change_moves_the_branch_to_its_next_revision()
    {
        var branch = Branch();

        branch.ChangeStatus(SchoolStatus.Inactive, Operation);

        Assert.That(
            (branch.Status, branch.Revision, branch.LastOperationId),
            Is.EqualTo((SchoolStatus.Inactive, 2L, Operation))
        );
    }
}
