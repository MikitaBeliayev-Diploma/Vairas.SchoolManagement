namespace Vairas.SchoolManagement.Controllers.MySchool;

[Authorize(Policy = "SchoolEntry"), Route("api/v1/users/me")]
public sealed class MySchoolController(
    ISchoolService schools,
    IEnrollmentService enrollments,
    IInvitationService invitations,
    ISchoolActorFactory actors
) : VairasApiBaseController
{
    /// <summary>Discover active schools and current local roles of this user.</summary>
    [HttpGet("schools", Name = "getMySchools")]
    public async Task<ActionResult<IReadOnlyList<WorkspaceResponse>>> Schools(CancellationToken ct)
    {
        if (Vairas.Delegation.ReadPreviewDelegation.Marked(User))
        {
            return Forbid();
        }

        return Ok(
            (await schools.WorkspacesAsync(await actors.CreateAsync(HttpContext, ct), ct))
                .Select(x => x.ToResponse())
                .ToArray()
        );
    }

    /// <summary>List only invitations addressed to the authenticated global UserId.</summary>
    [HttpGet("invitations", Name = "getMyInvitations")]
    public async Task<ActionResult<InvitationListResponse>> Invitations(
        Guid? schoolId,
        int? limit,
        string? cursor,
        CancellationToken ct
    ) =>
        Ok(
            (
                await invitations.MyInvitationsAsync(
                    schoolId,
                    limit ?? 20,
                    cursor,
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );

    /// <summary>
    /// Read the caller's own enrollments; with scope "school" and a schoolId, the enrollments of that school the caller may
    /// see under the current school relationships (an administrator all, a teacher those of the assigned groups).
    /// </summary>
    [HttpGet("enrollments", Name = "getMyEnrollments")]
    public async Task<ActionResult<IReadOnlyList<EnrollmentResponse>>> Enrollments(
        [FromQuery] string? scope,
        [FromQuery] Guid? schoolId,
        CancellationToken ct
    )
    {
        if (scope is not (null or "mine" or "school") || scope == "school" && schoolId is null)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        if (scope == "school")
        {
            // A delegated token is bound to one school; the assistant cannot widen it by naming another.
            if (
                Vairas.Delegation.ReadPreviewDelegation.Marked(User)
                && Vairas.Delegation.ReadPreviewDelegation.Parse(User, 2).School != schoolId
            )
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            return Ok(
                (
                    await enrollments.VisibleEnrollmentsAsync(
                        schoolId!.Value,
                        await actors.CreateAsync(HttpContext, ct),
                        ct
                    )
                )
                    .Select(x => x.ToResponse())
                    .ToArray()
            );
        }
        var result = (await enrollments.MyEnrollmentsAsync(await actors.CreateAsync(HttpContext, ct), ct))
            .Select(x => x.ToResponse())
            .ToArray();
        if (Vairas.Delegation.ReadPreviewDelegation.Marked(User))
        {
            var bound = Vairas.Delegation.ReadPreviewDelegation.Parse(User, 2);
            return Ok(result.Where(e => e.SchoolId == bound.School).ToArray());
        }
        return Ok(result);
    }
}
