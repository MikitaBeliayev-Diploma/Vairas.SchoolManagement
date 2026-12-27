using NUnit.Framework;
using Vairas.SchoolManagement.Business;
using Vairas.SchoolManagement.Domain;

namespace Vairas.SchoolManagement.Tests;

/// <summary>Names of the people of a school are shown to its current administrator only.</summary>
[TestFixture, Category("Unit")]
public sealed class PeopleBusinessTests : BusinessFixture
{
    [Test]
    public async Task Administrator_reads_names_and_current_roles_of_school_members_only()
    {
        Member(Target, SchoolRole.Teacher);
        var ended = Member(Other, SchoolRole.Student);
        ended.EndedAt = Clock.Now.AddHours(-1);
        var outsider = Guid.NewGuid();
        Activity.Names[AdminUser] = new(AdminUser, "Asta", "Admin", null, null);
        Activity.Names[Target] = new(Target, "Tomas", "Teacher", null, Teacher);
        Activity.Names[Other] = new(Other, "Saule", "Student", Student, null);
        Activity.Names[outsider] = new(outsider, "Never", "Shown", null, null);

        var people = await Service.PeopleAsync(School, Admin, default);

        Assert.That(people.Select(x => x.UserId), Is.EquivalentTo(new[] { AdminUser, Target, Other }));
        var teacher = people.Single(x => x.UserId == Target);
        Assert.That(
            (teacher.FirstName, teacher.LastName, teacher.TeacherId),
            Is.EqualTo(("Tomas", "Teacher", (Guid?)Teacher))
        );
        Assert.That(teacher.Roles, Is.EqualTo(new[] { "Teacher" }));
        Assert.That(
            people.Single(x => x.UserId == Other).Roles,
            Is.Empty,
            "an ended membership keeps the name for history but gives no current role"
        );
        Assert.That(people.Select(x => x.LastName), Is.Ordered);
        Assert.That(Store.Commits, Is.Zero);
    }

    [Test]
    public void Teachers_students_outsiders_and_a_platform_operator_without_membership_are_not_told_names()
    {
        Member(Target, SchoolRole.Teacher);
        var operatorUser = Guid.NewGuid();
        Access.PlatformOperatorUserIds = [operatorUser];
        foreach (var user in new[] { Target, Other, operatorUser })
        {
            Assert.That(
                Business
                    .ThrowsBusinessAsync(async () => await Service.PeopleAsync(School, Actor(user), default))
                    .HttpStatus(),
                Is.EqualTo(404)
            );
        }
    }

    [Test]
    public void Names_are_not_guessed_when_User_Management_is_unavailable()
    {
        var service = new SchoolService(Store, new UnavailableNames(Activity), Access, Clock);
        Assert.That(
            Business.ThrowsBusinessAsync(async () => await service.PeopleAsync(School, Admin, default)).HttpStatus(),
            Is.EqualTo(503)
        );
    }

    [Test]
    public async Task School_wide_enrollments_carry_learner_names_for_the_administrator_only()
    {
        Enroll();
        Member(Other, SchoolRole.Student);
        Activity.Names[Other] = new(Other, "Saule", "Student", Student, null);

        var listed = await Service.VisibleEnrollmentsAsync(School, Admin, default);
        Assert.That(listed.Single().StudentName, Is.EqualTo("Saule Student"));

        var unavailable = new SchoolService(Store, new UnavailableNames(Activity), Access, Clock);
        Assert.That(
            (await unavailable.VisibleEnrollmentsAsync(School, Admin, default)).Single().StudentName,
            Is.Null,
            "the list does not depend on User Management"
        );

        // The learner reads their own enrollment through the same list without anyone's name.
        var own = await Service.VisibleEnrollmentsAsync(School, Actor(Other), default);
        Assert.That(own.Select(x => x.StudentName), Has.All.Null);
    }

    private sealed class UnavailableNames(MemoryActivity inner) : IUserActivity
    {
        public Task RequireActiveAsync(Guid userId, CancellationToken ct) => inner.RequireActiveAsync(userId, ct);

        public Task<ProfileBinding> BindingAsync(string kind, Guid profileId, CancellationToken ct) =>
            inner.BindingAsync(kind, profileId, ct);
    }
}
