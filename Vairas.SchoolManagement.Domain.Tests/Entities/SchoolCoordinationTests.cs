namespace Vairas.SchoolManagement.Domain.Tests.Entities;

[TestFixture, Category("Unit")]
public sealed class SchoolCoordinationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Operation = Guid.NewGuid();

    private static SchoolCoordination Coordination()
    {
        return new SchoolCoordination
        {
            OperationId = Operation,
            SchoolId = Guid.NewGuid(),
            ActorUserId = Guid.NewGuid(),
            ResultId = Guid.NewGuid(),
            BeforeRevision = 1,
            AfterRevision = 2,
            EffectiveFrom = Now,
        };
    }

    [Test]
    public void A_change_starts_pending_without_a_transition()
    {
        var coordination = Coordination();

        Assert.That(
            (coordination.State, coordination.TransitionJson, coordination.PayloadHash),
            Is.EqualTo((CoordinationStates.Pending, "", ""))
        );
    }

    [Test]
    public void The_transition_is_saved_with_its_hash()
    {
        var coordination = Coordination();

        coordination.SaveTransition("{}", "hash");

        Assert.That((coordination.TransitionJson, coordination.PayloadHash), Is.EqualTo(("{}", "hash")));
    }

    [Test]
    public void A_change_is_applied_here_and_then_committed()
    {
        var coordination = Coordination();

        coordination.MarkApplied();
        Assert.That(coordination.State, Is.EqualTo(CoordinationStates.LocalApplied));

        coordination.Commit();
        Assert.That(coordination.State, Is.EqualTo(CoordinationStates.Committed));
    }

    [Test]
    public void A_change_Scheduling_prepared_is_withdrawn_there_before_it_is_aborted()
    {
        var coordination = Coordination();

        coordination.RequestAbort();
        Assert.That(coordination.State, Is.EqualTo(CoordinationStates.AbortPending));

        coordination.Abort();
        Assert.That(coordination.State, Is.EqualTo(CoordinationStates.Aborted));
    }
}
