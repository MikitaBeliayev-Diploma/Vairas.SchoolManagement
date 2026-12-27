namespace Vairas.SchoolManagement.Domain.Tests.Entities;

[TestFixture, Category("Unit")]
public sealed class SchoolInvitationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Operation = Guid.NewGuid();

    private static SchoolInvitation Invitation(SchoolRole role)
    {
        return new SchoolInvitation
        {
            InvitationId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            TargetUserId = Guid.NewGuid(),
            Role = role,
            CategoryCode = role == SchoolRole.Student ? "B" : null,
            Status = InvitationStatus.Pending,
            Revision = 1,
            CreatedAt = Now.AddDays(-1),
            ExpiresAt = Now.AddDays(6),
            IssuedOperationId = Guid.NewGuid(),
        };
    }

    [Test]
    public void An_accepted_staff_invitation_names_the_membership_and_no_enrollment()
    {
        var invitation = Invitation(SchoolRole.Teacher);
        var membership = Guid.NewGuid();

        invitation.Accept(membership, null, Now, Operation);

        Assert.Multiple(() =>
        {
            Assert.That((invitation.Status, invitation.Revision), Is.EqualTo((InvitationStatus.Accepted, 2L)));
            Assert.That((invitation.AcceptedAt, invitation.AcceptedOperationId), Is.EqualTo((Now, Operation)));
            Assert.That(invitation.ResultMembershipId, Is.EqualTo(membership));
            Assert.That(invitation.ResultEnrollmentId, Is.Null);
            Assert.That(
                (invitation.RevokedAt, invitation.RevokedOperationId),
                Is.EqualTo(((DateTimeOffset?)null, (Guid?)null))
            );
        });
    }

    [Test]
    public void An_accepted_student_invitation_names_the_enrollment_too()
    {
        var invitation = Invitation(SchoolRole.Student);
        var enrollment = Guid.NewGuid();

        invitation.Accept(Guid.NewGuid(), enrollment, Now, Operation);

        Assert.That(invitation.ResultEnrollmentId, Is.EqualTo(enrollment));
    }

    [Test]
    public void A_revoked_invitation_keeps_no_result()
    {
        var invitation = Invitation(SchoolRole.Teacher);

        invitation.Revoke(Now, Operation);

        Assert.Multiple(() =>
        {
            Assert.That((invitation.Status, invitation.Revision), Is.EqualTo((InvitationStatus.Revoked, 2L)));
            Assert.That((invitation.RevokedAt, invitation.RevokedOperationId), Is.EqualTo((Now, Operation)));
            Assert.That(invitation.ResultMembershipId, Is.Null);
            Assert.That(invitation.AcceptedAt, Is.Null);
        });
    }
}
