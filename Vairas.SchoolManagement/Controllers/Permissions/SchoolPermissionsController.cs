namespace Vairas.SchoolManagement.Controllers.Permissions;

[Authorize(Policy = AuthorizationPolicies.SchoolEntry), Route("api/v1/schools/{schoolId:guid}")]
public sealed class SchoolPermissionsController(
    ISchoolChangeService changes,
    ISchoolChangeCoordinator coordinator,
    ISchoolActorFactory actors
) : VairasApiBaseController
{
    /// <summary>Platform operator grants SchoolRuleOwner to an Administrator or Assessor to a Teacher.</summary>
    [HttpPost("memberships/{membershipId:guid}/permissions")]
    public async Task<ActionResult<SchoolChangeResponse>> Grant(
        Guid schoolId,
        Guid membershipId,
        GrantPermissionRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        return Ok(
            (
                await changes.ChangeAsync(
                    schoolId,
                    operation,
                    new(SchoolChangeKinds.GrantPermission, membershipId, Permission: request.Permission),
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );
    }

    /// <summary>Revoke an exact permission grant with an accountable reason.</summary>
    [HttpPost("permission-grants/{grantId:guid}/revocation")]
    public async Task<ActionResult<SchoolChangeResponse>> Revoke(
        Guid schoolId,
        Guid grantId,
        RevokePermissionRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        SchoolRules.Text(request.Reason, 500);
        return Ok(
            (
                await changes.ChangeAsync(
                    schoolId,
                    operation,
                    new(SchoolChangeKinds.RevokePermission, grantId, Reason: request.Reason),
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );
    }

    /// <summary>Read only the caller's coordination outcome or a configured operator's scope.</summary>
    [HttpGet("activation-operations/{operationId:guid}")]
    public async Task<ActionResult<SchoolChangeResponse>> Outcome(Guid schoolId, Guid operationId, CancellationToken ct)
    {
        return Ok(
            (
                await changes.OutcomeAsync(schoolId, operationId, await actors.CreateAsync(HttpContext, ct), ct)
            ).ToResponse()
        );
    }

    /// <summary>Platform operator aborts only an intent with no local School commit; unknown Scheduling outcomes retain protection.</summary>
    [HttpPost("activation-operations/{operationId:guid}/abort")]
    public async Task<ActionResult<SchoolChangeResponse>> Abort(
        Guid schoolId,
        Guid operationId,
        RevokePermissionRequest request,
        CancellationToken ct
    )
    {
        return Ok(
            (
                await coordinator.AbortAsync(
                    schoolId,
                    operationId,
                    request.Reason,
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );
    }

    /// <summary>Remove one group association through the same durable reservation protocol.</summary>
    [HttpPost("enrollments/{enrollmentId:guid}/group-removal")]
    public async Task<ActionResult<SchoolChangeResponse>> RemoveGroup(
        Guid schoolId,
        Guid enrollmentId,
        GroupAssignmentRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        return Ok(
            (
                await changes.ChangeAsync(
                    schoolId,
                    operation,
                    new(
                        SchoolChangeKinds.RemoveGroup,
                        enrollmentId,
                        request.ExpectedRevision,
                        GroupId: request.GroupId
                    ),
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );
    }
}
