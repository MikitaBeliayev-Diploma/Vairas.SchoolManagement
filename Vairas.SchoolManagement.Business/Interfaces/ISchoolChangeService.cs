namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Accepts a change of the school that Scheduling has to agree to.</summary>
public interface ISchoolChangeService
{
    Task<SchoolChangeResponse> ChangeAsync(
        Guid school,
        Guid operation,
        SchoolChangeRequest request,
        SchoolActor actor,
        CancellationToken ct
    );

    Task<SchoolChangeResponse> OutcomeAsync(Guid school, Guid operation, SchoolActor actor, CancellationToken ct);

    Task<SchedulingDecision> DecisionAsync(Guid school, Guid operation, CancellationToken ct);
}
