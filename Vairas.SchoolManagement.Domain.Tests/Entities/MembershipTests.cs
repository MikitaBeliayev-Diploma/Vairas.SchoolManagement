namespace Vairas.SchoolManagement.Domain.Tests.Entities;

[TestFixture, Category("Unit")]
public sealed class MembershipTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Operation = Guid.NewGuid();

    [Test]
    public void A_membership_ends_at_one_moment_under_its_operation()
    {
        var membership = new SchoolMembership
        {
            MembershipId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Role = SchoolRole.Teacher,
            StartedAt = Now.AddDays(-30),
            Revision = 1,
            LastOperationId = Guid.NewGuid(),
        };

        membership.End(Now, Operation);

        Assert.That(
            (membership.EndedAt, membership.Revision, membership.LastOperationId),
            Is.EqualTo((Now, 2L, Operation))
        );
    }

    [Test]
    public void A_permission_ends_under_the_operation_that_ended_it()
    {
        var granted = Guid.NewGuid();
        var grant = new MembershipPermissionGrant
        {
            GrantId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            MembershipId = Guid.NewGuid(),
            Permission = Permission.Assessor,
            StartedAt = Now.AddDays(-30),
            GrantedOperationId = granted,
        };

        grant.End(Now, Operation);

        Assert.That(
            (grant.EndedAt, grant.EndedOperationId, grant.GrantedOperationId),
            Is.EqualTo((Now, Operation, granted))
        );
    }

    [Test]
    public void A_teacher_assignment_ends_at_one_moment_under_its_operation()
    {
        var assignment = new TeacherGroupAssignment
        {
            AssignmentId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            TeacherId = Guid.NewGuid(),
            GroupId = Guid.NewGuid(),
            AssignedAt = Now.AddDays(-30),
            Revision = 1,
            LastOperationId = Guid.NewGuid(),
        };

        assignment.End(Now, Operation);

        Assert.That(
            (assignment.EndedAt, assignment.Revision, assignment.LastOperationId),
            Is.EqualTo((Now, 2L, Operation))
        );
    }

    [Test]
    public void A_student_leaves_a_group_at_one_moment_under_its_operation()
    {
        var association = new StudentGroupMembership
        {
            MembershipId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            EnrollmentId = Guid.NewGuid(),
            GroupId = Guid.NewGuid(),
            JoinedAt = Now.AddDays(-30),
            AssociationProgramVersionId = Guid.NewGuid(),
            AssociationVerifiedAt = Now.AddDays(-30),
            Revision = 1,
            LastOperationId = Guid.NewGuid(),
        };

        association.Leave(Now, Operation);

        Assert.That(
            (association.LeftAt, association.Revision, association.LastOperationId),
            Is.EqualTo((Now, 2L, Operation))
        );
    }
}
