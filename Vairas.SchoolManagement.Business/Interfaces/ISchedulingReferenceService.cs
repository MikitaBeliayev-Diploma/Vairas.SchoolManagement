namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Confirms to Scheduling that the resources a draft or a rule names belong to the school.</summary>
public interface ISchedulingReferenceService
{
    Task<PlanningReferencesDto> PlanningReferencesAsync(CheckPlanningReferencesCommand request, CancellationToken ct);

    Task<RuleScopeDto> RuleScopeAsync(CheckRuleScopeCommand request, CancellationToken ct);
}
