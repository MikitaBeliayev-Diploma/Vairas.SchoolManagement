namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Confirms to Scheduling that the resources a draft or a rule names belong to the school.</summary>
public interface ISchedulingReferenceService
{
    Task<PlanningReferencesResponse> PlanningReferencesAsync(PlanningReferencesRequest r, CancellationToken ct);

    Task<RuleScopeResponse> RuleScopeAsync(RuleScopeRequest r, CancellationToken ct);
}
