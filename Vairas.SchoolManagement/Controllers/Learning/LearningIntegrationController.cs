namespace Vairas.SchoolManagement.Controllers.Learning;

[Route("internal/v1/learning"), Authorize(Policy = AuthorizationPolicies.LearningRead)]
public sealed class LearningIntegrationController(ISchoolLearningService service) : VairasApiBaseController
{
    /// <summary>Current scoped Learning authority or read-only integration metadata; no membership is created.</summary>
    [HttpPost("authority", Name = "getLearningAuthority")]
    public async Task<ActionResult<LearningAuthorityResponse>> Authority(
        LearningAuthorityRequest request,
        CancellationToken ct
    )
    {
        return Ok((await service.AuthorityAsync(request.ToCommand(), ct)).ToResponse());
    }

    /// <summary>Finite School-owned resources for Learning curriculum demand construction.</summary>
    [HttpPost("planning-resources", Name = "getLearningPlanningResources")]
    public async Task<ActionResult<LearningPlanningResourcesResponse>> Resources(
        LearningPlanningResourcesRequest request,
        CancellationToken ct
    )
    {
        return Ok((await service.ResourcesAsync(request.ToCommand(), ct)).ToResponse());
    }
}
