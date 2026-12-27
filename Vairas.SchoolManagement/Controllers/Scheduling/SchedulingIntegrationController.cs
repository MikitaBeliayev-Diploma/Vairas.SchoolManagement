namespace Vairas.SchoolManagement.Controllers.Scheduling;

[Route("internal/v1/scheduling")]
public sealed class SchedulingIntegrationController(
    ISchedulingAuthorityService schedulingAuthority,
    ISchedulingReferenceService references,
    ISchoolChangeService changes
) : VairasApiBaseController
{
    /// <summary>Current School authorization, exact interval and roster for Scheduling.</summary>
    [HttpPost("snapshots"), Authorize(Policy = AuthorizationPolicies.SchedulingRead)]
    public async Task<ActionResult<SchedulingSnapshot>> Snapshot(
        SchedulingSnapshotRequest request,
        CancellationToken ct
    )
    {
        return Ok((await schedulingAuthority.SnapshotAsync(request.ToCommand(), ct)).ToResponse());
    }

    /// <summary>Current school membership and explicit special permission evidence.</summary>
    [HttpGet("access"), Authorize(Policy = AuthorizationPolicies.SchedulingRead)]
    public async Task<ActionResult<SchedulingSnapshot>> Access(Guid schoolId, Guid actorUserId, CancellationToken ct)
    {
        return Ok((await schedulingAuthority.AccessAsync(schoolId, actorUserId, ct)).ToResponse());
    }

    /// <summary>Authorize the exact School rule resource scope.</summary>
    [HttpPost("rule-scope"), Authorize(Policy = AuthorizationPolicies.SchedulingRead)]
    public async Task<ActionResult<RuleScopeResponse>> RuleScope(RuleScopeRequest request, CancellationToken ct)
    {
        return Ok((await references.RuleScopeAsync(request.ToCommand(), ct)).ToResponse());
    }

    /// <summary>Confirm that every resource named by a scheduling draft belongs to the administrator's school.</summary>
    [HttpPost("planning-references"), Authorize(Policy = AuthorizationPolicies.SchedulingRead)]
    public async Task<ActionResult<PlanningReferencesResponse>> PlanningReferences(
        PlanningReferencesRequest request,
        CancellationToken ct
    )
    {
        return Ok((await references.PlanningReferencesAsync(request.ToCommand(), ct)).ToResponse());
    }

    /// <summary>Return the durable local decision for Scheduling finalize/abort reconciliation.</summary>
    [HttpGet("coordination/{operationId:guid}"), Authorize(Policy = AuthorizationPolicies.CoordinationRead)]
    public async Task<ActionResult<SchedulingDecision>> Decision(Guid operationId, Guid schoolId, CancellationToken ct)
    {
        return Ok((await changes.DecisionAsync(schoolId, operationId, ct)).ToResponse());
    }
}
