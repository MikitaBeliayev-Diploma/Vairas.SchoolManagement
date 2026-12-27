namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>What the planning of a school needs to know about its enrollments.</summary>
public interface IPlanningInputsService
{
    Task<PlanningInputsResponse> PlanningAsync(Guid school, SchoolActor actor, CancellationToken ct);
}
