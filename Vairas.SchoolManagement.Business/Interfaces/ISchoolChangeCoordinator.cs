namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Carries a recorded change through Scheduling to its end: applied and committed, or aborted.</summary>
public interface ISchoolChangeCoordinator
{
    Task<SchoolChangeResponse> ResumeAsync(Guid school, Guid operation, CancellationToken ct);

    Task<SchoolChangeResponse> AbortAsync(
        Guid school,
        Guid operation,
        string reason,
        SchoolActor actor,
        CancellationToken ct
    );
}
