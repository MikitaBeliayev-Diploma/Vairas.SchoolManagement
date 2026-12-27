namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Accepts a change of the school that Scheduling has to agree to.</summary>
public interface ISchoolChangeService
{
    Task<SchoolChangeDto> ChangeAsync(
        Guid school,
        Guid operation,
        SchoolChangeCommand request,
        SchoolActor actor,
        CancellationToken ct
    );

    Task<SchoolChangeDto> OutcomeAsync(Guid school, Guid operation, SchoolActor actor, CancellationToken ct);

    Task<SchedulingDecisionDto> DecisionAsync(Guid school, Guid operation, CancellationToken ct);
}
