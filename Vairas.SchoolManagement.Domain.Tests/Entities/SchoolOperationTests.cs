namespace Vairas.SchoolManagement.Domain.Tests.Entities;

[TestFixture, Category("Unit")]
public sealed class SchoolOperationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Operation = Guid.NewGuid();

    private static SchoolOperation Pending()
    {
        return new SchoolOperation
        {
            OperationId = Operation,
            SchoolId = Guid.NewGuid(),
            CommandName = "EndEnrollment",
            TargetKind = "Enrollment",
            TargetId = Guid.NewGuid(),
            ActorUserId = Guid.NewGuid(),
            Channel = OperationChannel.Web,
            Status = OperationStatus.Pending,
            RequestFingerprint = "fingerprint",
            RequestedAt = Now.AddMinutes(-1),
            CoordinationRequired = true,
        };
    }

    [Test]
    public void A_committed_operation_is_resolved_with_the_committed_outcome()
    {
        var operation = Pending();

        operation.Commit(Now);

        Assert.That(
            (operation.Status, operation.ResolvedAt, operation.OutcomeCode),
            Is.EqualTo((OperationStatus.Committed, Now, "COMMITTED"))
        );
    }

    [TestCase("SCHEDULING_REJECTED")]
    [TestCase("OPERATOR_ABORTED")]
    public void A_rejected_operation_is_resolved_with_the_outcome_it_was_given(string outcome)
    {
        var operation = Pending();

        operation.Reject(outcome, Now);

        Assert.That(
            (operation.Status, operation.ResolvedAt, operation.OutcomeCode),
            Is.EqualTo((OperationStatus.Rejected, Now, outcome))
        );
    }

    [Test]
    public void An_applied_operation_waits_for_Scheduling_with_the_new_school_revision()
    {
        var operation = Pending();

        operation.AwaitCommit(7);

        Assert.That(
            (operation.Status, operation.ResultingSchoolRevision, operation.ResolvedAt),
            Is.EqualTo((OperationStatus.ReconciliationPending, 7L, (DateTimeOffset?)null))
        );
    }

    [Test]
    public void A_withdrawal_asked_by_an_operator_waits_for_Scheduling()
    {
        var operation = Pending();

        operation.AwaitAbort();

        Assert.That(
            (operation.Status, operation.OutcomeCode, operation.ResolvedAt),
            Is.EqualTo((OperationStatus.ReconciliationPending, "OPERATOR_ABORT_REQUESTED", (DateTimeOffset?)null))
        );
    }
}
