namespace Vairas.SchoolManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class AssistantAccessTests
{
    [Test]
    public async Task Access_requires_actual_active_membership_and_changes_on_end_rejoin_or_permissions()
    {
        var clock = new TestClock();
        var store = new TestDatabase(clock);
        var school = Guid.NewGuid();
        var actor = Guid.NewGuid();
        store.Rows.Add(
            new School
            {
                SchoolId = school,
                Name = "Synthetic",
                Status = SchoolStatus.Active,
            }
        );
        var service = store.Create<AssistantAccessService>(clock);
        Assert.That((await service.ReadAsync(new(school, actor), default)).Allowed, Is.False);
        var member = new SchoolMembership
        {
            LastOperationId = Guid.NewGuid(),
            SchoolId = school,
            MembershipId = Guid.NewGuid(),
            UserId = actor,
            Role = SchoolRole.Administrator,
            Revision = 1,
            StartedAt = clock.Now.AddDays(-1),
        };
        store.Rows.Add(member);
        var first = await service.ReadAsync(new(school, actor), default);
        Assert.That(first.Allowed && first.CanAudit, Is.True);
        store.Rows.Add(
            new MembershipPermissionGrant
            {
                GrantedOperationId = Guid.NewGuid(),
                SchoolId = school,
                MembershipId = member.MembershipId,
                GrantId = Guid.NewGuid(),
                Permission = Permission.Assessor,
                StartedAt = clock.Now,
            }
        );
        var grant = await service.ReadAsync(new(school, actor), default);
        Assert.That(grant.AccessStamp, Is.Not.EqualTo(first.AccessStamp));
        member.EndedAt = clock.Now;
        member.Revision++;
        Assert.That((await service.ReadAsync(new(school, actor), default)).Allowed, Is.False);
        store.Rows.Add(
            new SchoolMembership
            {
                LastOperationId = Guid.NewGuid(),
                SchoolId = school,
                MembershipId = Guid.NewGuid(),
                UserId = actor,
                Role = SchoolRole.Student,
                Revision = 1,
                StartedAt = clock.Now,
            }
        );
        var rejoin = await service.ReadAsync(new(school, actor), default);
        Assert.That(rejoin.Allowed, Is.True);
        Assert.That(rejoin.CanAudit, Is.False);
        Assert.That(rejoin.AccessStamp, Is.Not.EqualTo(first.AccessStamp));
        Assert.That((await service.ReadAsync(new(Guid.NewGuid(), actor), default)).Allowed, Is.False);
    }
}
