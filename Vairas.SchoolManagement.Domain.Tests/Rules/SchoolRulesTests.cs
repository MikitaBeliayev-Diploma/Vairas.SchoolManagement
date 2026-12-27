namespace Vairas.SchoolManagement.Domain.Tests.Rules;

[TestFixture, Category("Unit")]
public sealed class SchoolRulesTests
{
    private static readonly Guid Target = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);

    private static VairasBaseException Error(TestDelegate action, string code)
    {
        var e = Assert.Catch<VairasBaseException>(action)!;
        Assert.That(e.Reason.Code, Is.EqualTo(code));
        return e;
    }

    [Test]
    public void Rules_reject_empty_ids_bad_revision_and_invalid_invitation_shape()
    {
        Error(() => SchoolRules.Id(Guid.Empty), "VALIDATION_FAILED");
        Error(() => SchoolRules.Revision(null), "VALIDATION_FAILED");
        Error(() => SchoolRules.Revision(0), "VALIDATION_FAILED");
        Error(() => SchoolRules.Text(" ", 20), "VALIDATION_FAILED");
        Error(() => SchoolRules.Text("too long", 2), "VALIDATION_FAILED");
        Error(() => SchoolRules.InvitationFields(Target, (SchoolRole)99, null), "VALIDATION_FAILED");
        Error(() => SchoolRules.InvitationFields(Target, SchoolRole.Teacher, "B"), "VALIDATION_FAILED");
        Error(() => SchoolRules.InvitationFields(Target, SchoolRole.Student, null), "VALIDATION_FAILED");
        Error(
            () =>
                SchoolRules.Replay(
                    new()
                    {
                        OperationId = Guid.NewGuid(),
                        SchoolId = Guid.NewGuid(),
                        TargetId = Guid.NewGuid(),
                        ActorUserId = Target,
                        RequestFingerprint = "a",
                        Status = OperationStatus.Rejected,
                    },
                    "a",
                    Target
                ),
            "BUSINESS_RULE_REJECTED"
        );
        Error(
            () =>
                SchoolRules.Replay(
                    new()
                    {
                        OperationId = Guid.NewGuid(),
                        SchoolId = Guid.NewGuid(),
                        TargetId = Guid.NewGuid(),
                        ActorUserId = Target,
                        RequestFingerprint = "a",
                        Status = OperationStatus.Pending,
                    },
                    "a",
                    Target
                ),
            "OUTCOME_UNKNOWN"
        );
        Assert.That(SchoolRules.Covers(Now, null, Now, Now.AddDays(1)), Is.True);
    }

    [Test]
    public void Something_is_in_effect_from_its_start_up_to_but_not_including_its_end()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SchoolRules.Effective(Now, null, Now), Is.True);
            Assert.That(SchoolRules.Effective(Now.AddSeconds(1), null, Now), Is.False);
            Assert.That(SchoolRules.Effective(Now.AddDays(-1), Now.AddSeconds(1), Now), Is.True);
            Assert.That(SchoolRules.Effective(Now.AddDays(-1), Now, Now), Is.False);
        });
    }

    [Test]
    public void An_interval_ends_after_it_starts_and_stays_within_supported_years()
    {
        Assert.DoesNotThrow(() => SchoolRules.Interval(Now, Now.AddHours(1)));
        Error(() => SchoolRules.Interval(Now, Now), "VALIDATION_FAILED");
        Error(() => SchoolRules.Interval(Now.AddHours(1), Now), "VALIDATION_FAILED");
        Error(() => SchoolRules.Interval(new(1899, 12, 31, 0, 0, 0, TimeSpan.Zero), Now), "VALIDATION_FAILED");
        Error(() => SchoolRules.Interval(Now, new(9999, 1, 1, 0, 0, 0, TimeSpan.Zero)), "VALIDATION_FAILED");
    }

    [Test]
    public void A_revision_other_than_the_expected_one_is_a_conflict()
    {
        Assert.DoesNotThrow(() => SchoolRules.Match(3, 3));
        Assert.That(Error(() => SchoolRules.Match(2, 3), "REVISION_CONFLICT"), Is.InstanceOf<ConflictException>());
    }

    [Test]
    public void Only_a_pending_invitation_that_has_not_expired_can_be_acted_on()
    {
        var invitation = Invitation();
        Assert.DoesNotThrow(() => SchoolRules.Pending(invitation, Now));
        Assert.That(
            Error(() => SchoolRules.Pending(invitation, invitation.ExpiresAt), "INVITATION_EXPIRED"),
            Is.InstanceOf<GoneException>()
        );

        invitation.Revoke(Now, Guid.NewGuid());

        Assert.That(
            Error(() => SchoolRules.Pending(invitation, Now), "INVITATION_TERMINAL"),
            Is.InstanceOf<ConflictException>()
        );
    }

    private static SchoolInvitation Invitation()
    {
        return new SchoolInvitation
        {
            InvitationId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            TargetUserId = Target,
            Role = SchoolRole.Teacher,
            Status = InvitationStatus.Pending,
            Revision = 1,
            CreatedAt = Now,
            ExpiresAt = Now.AddDays(7),
            IssuedOperationId = Guid.NewGuid(),
        };
    }
}
