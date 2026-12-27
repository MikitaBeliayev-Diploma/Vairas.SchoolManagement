namespace Vairas.SchoolManagement.Controllers.Assistant;

[Route("internal/v1/assistant/access"), Authorize(Policy = AuthorizationPolicies.AssistantRead)]
public sealed class AssistantAccessController(IAssistantAccessService service) : VairasApiBaseController
{
    /// <summary>Read the current membership epoch without chat contents or membership listings.</summary>
    [HttpPost(Name = "getAssistantAccess")]
    public async Task<ActionResult<AssistantAccessResponse>> Read(AssistantAccessRequest request, CancellationToken ct)
    {
        return Ok((await service.ReadAsync(request.ToCommand(), ct)).ToResponse());
    }
}
