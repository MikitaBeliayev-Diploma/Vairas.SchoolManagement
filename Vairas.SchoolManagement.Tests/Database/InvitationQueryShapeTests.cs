namespace Vairas.SchoolManagement.Tests.Database;

/// <summary>The SQL the repository builds for a page of invitations; it is rendered without a connection.</summary>
[TestFixture, Category("Unit")]
public sealed class InvitationQueryShapeTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid School = Guid.NewGuid();
    private static readonly Guid Target = Guid.NewGuid();

    [TestCase(false)]
    [TestCase(true)]
    public void Provider_query_filters_orders_and_limits_before_materialization(bool cursor)
    {
        using var db = new SchoolDbContext(
            new DbContextOptionsBuilder<SchoolDbContext>()
                .UseSchool("Host=localhost;Database=query_shape;Username=unused")
                .Options
        );
        var after = cursor ? new InvitationCursor(Now, School, Guid.NewGuid()) : null;
        var sql = InvitationRepository.PageOfTarget(db, School, Target, 3, after).ToQueryString();
        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("WHERE school_id=@").And.Contain("AND target_user_id=@"));
            Assert.That(sql, Does.Contain("ORDER BY created_at,school_id,invitation_id LIMIT @"));
            Assert.That(sql.Contains("AND (created_at,school_id,invitation_id)>"), Is.EqualTo(cursor));
            Assert.That(db.ChangeTracker.Entries(), Is.Empty);
        });
    }
}
