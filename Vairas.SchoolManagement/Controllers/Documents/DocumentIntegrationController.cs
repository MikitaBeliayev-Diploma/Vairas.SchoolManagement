namespace Vairas.SchoolManagement.Controllers.Documents;

[Route("internal/v1/documents"), Authorize(Policy = AuthorizationPolicies.DocumentsRead)]
public sealed class DocumentIntegrationController(ISchoolDocumentService service) : VairasApiBaseController
{
    /// <summary>Read exact current school/enrollment authority and minimal rendering metadata.</summary>
    [HttpPost("authority", Name = "getDocumentAuthority")]
    public async Task<ActionResult<DocumentAuthorityResponse>> Authority(
        DocumentAuthorityRequest request,
        CancellationToken ct
    )
    {
        return Ok((await service.AuthorityAsync(request.ToCommand(), ct)).ToResponse());
    }
}
