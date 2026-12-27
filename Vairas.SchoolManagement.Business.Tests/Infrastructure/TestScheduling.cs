namespace Vairas.SchoolManagement.Business.Tests.Infrastructure;

/// <summary>
/// Scheduling as a test sees it: a Moq double of <see cref="ISchoolSchedulingClient"/> that prepares and finishes
/// transitions the way the test asked it to and counts the calls.
/// </summary>
public sealed class TestScheduling
{
    private readonly Mock<ISchoolSchedulingClient> scheduling = new(MockBehavior.Strict);

    public TestScheduling()
    {
        scheduling.SetupGet(x => x.Enabled).Returns(() => Enabled);
        scheduling
            .Setup(x => x.PrepareAsync(It.IsAny<SchedulingTransition>(), It.IsAny<CancellationToken>()))
            .Returns((SchedulingTransition request, CancellationToken _) => Prepare(request));
        scheduling
            .Setup(x =>
                x.FinishAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .Returns(
                (Guid school, Guid operation, string decision, CancellationToken _) =>
                    Finish(school, operation, decision)
            );
        scheduling
            .Setup(x =>
                x.ImpactsAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<Guid>(),
                    It.IsAny<DateTimeOffset>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(() => Task.FromResult<IReadOnlyList<SchedulingImpact>>(Impacts));
        scheduling
            .Setup(x =>
                x.ValidateProgrammeAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(ValidateProgramme);
    }

    public ISchoolSchedulingClient Object => scheduling.Object;

    public bool Enabled { get; set; } = true;
    public bool FailFinish { get; set; }
    public bool FailPrepare { get; set; }
    public bool RejectPrepare { get; set; }
    public int Preparations { get; private set; }
    public int Finishes { get; private set; }
    public Dictionary<Guid, SchedulingTransition> Transitions { get; } = [];
    public SchedulingImpact[] Impacts { get; set; } = [];

    /// <summary>When set, Scheduling refuses the programme of a group with this reason code.</summary>
    public string? ProgrammeRefusal { get; set; }

    private Task<SchedulingTransitionOutcome> Prepare(SchedulingTransition request)
    {
        Preparations++;
        if (RejectPrepare)
        {
            throw new ConflictException(FailureReasons.RevisionConflict);
        }

        Transitions[request.OperationId] = request;
        if (FailPrepare)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        return Task.FromResult(
            new SchedulingTransitionOutcome(request.OperationId, request.SchoolId, "Prepared", request.AfterRevision)
        );
    }

    private Task<SchedulingTransitionOutcome> Finish(Guid school, Guid operation, string decision)
    {
        Finishes++;
        if (FailFinish)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        return Task.FromResult(
            new SchedulingTransitionOutcome(
                operation,
                school,
                decision == "abort" ? "Aborted" : "Committed",
                Transitions[operation].AfterRevision
            )
        );
    }

    private Task ValidateProgramme()
    {
        return ProgrammeRefusal is string code
            ? throw new ConflictException(new FailureReason(code, "The command conflicts with current state."))
            : Task.CompletedTask;
    }
}
