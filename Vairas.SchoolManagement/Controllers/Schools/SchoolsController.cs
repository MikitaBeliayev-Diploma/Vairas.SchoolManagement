namespace Vairas.SchoolManagement.Controllers.Schools;

[Authorize(Policy = AuthorizationPolicies.SchoolEntry), Route("api/v1/schools/{schoolId:guid}")]
public sealed class SchoolsController(
    ISchoolService schools,
    IBranchService branches,
    ITrainingGroupService groups,
    ISchoolDirectoryService directory,
    IEnrollmentService enrollments,
    IPlanningInputsService planningInputs,
    ISchoolChangeService changes,
    ISchoolActorFactory actors
) : VairasApiBaseController
{
    /// <summary>List current teacher role identifiers for administrator resource selection.</summary>
    [HttpGet("teachers", Name = "listSchoolTeachers")]
    public async Task<ActionResult<IReadOnlyList<TeacherResourceResponse>>> Teachers(
        Guid schoolId,
        CancellationToken ct
    )
    {
        return Ok(
            (await directory.TeachersAsync(schoolId, await actors.CreateAsync(HttpContext, ct), ct))
                .Select(x => x.ToResponse())
                .ToArray()
        );
    }

    /// <summary>List only enrollments visible under the caller's current school relationships.</summary>
    [HttpGet("enrollments", Name = "listVisibleEnrollments")]
    public async Task<ActionResult<IReadOnlyList<EnrollmentResponse>>> Enrollments(Guid schoolId, CancellationToken ct)
    {
        return Ok(
            (await enrollments.VisibleEnrollmentsAsync(schoolId, await actors.CreateAsync(HttpContext, ct), ct))
                .Select(x => x.ToResponse())
                .ToArray()
        );
    }

    /// <summary>Read school metadata under current membership or configured operator authority.</summary>
    [HttpGet(Name = "getSchool")]
    public async Task<ActionResult<SchoolResponse>> Get(Guid schoolId, CancellationToken ct)
    {
        return Ok((await schools.GetSchoolAsync(schoolId, await actors.CreateAsync(HttpContext, ct), ct)).ToResponse());
    }

    /// <summary>Rename a school without changing eligibility.</summary>
    [HttpPatch("name", Name = "renameSchool")]
    public async Task<ActionResult<MutationResponse<SchoolResponse>>> Rename(
        Guid schoolId,
        RenameRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        return Ok(
            (
                await schools.RenameSchoolAsync(
                    schoolId,
                    operation,
                    request.ToCommand(),
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse(x => x.ToResponse())
        );
    }

    /// <summary>List branches in the authorized school.</summary>
    [HttpGet("branches", Name = "listBranches")]
    public async Task<ActionResult<IReadOnlyList<BranchResponse>>> Branches(Guid schoolId, CancellationToken ct)
    {
        return Ok(
            (await branches.BranchesAsync(schoolId, await actors.CreateAsync(HttpContext, ct), ct))
                .Select(x => x.ToResponse())
                .ToArray()
        );
    }

    /// <summary>Read one same-school branch.</summary>
    [HttpGet("branches/{branchId:guid}", Name = "getBranch")]
    public async Task<ActionResult<BranchResponse>> Branch(Guid schoolId, Guid branchId, CancellationToken ct)
    {
        return Ok(
            (await branches.BranchAsync(schoolId, branchId, await actors.CreateAsync(HttpContext, ct), ct)).ToResponse()
        );
    }

    /// <summary>Create a branch; this grants no membership or scheduling rights.</summary>
    [HttpPost("branches", Name = "createBranch")]
    public async Task<ActionResult<MutationResponse<BranchResponse>>> CreateBranch(
        Guid schoolId,
        CreateBranchRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        var result = (
            await branches.SaveBranchAsync(
                schoolId,
                null,
                operation,
                request.ToCommand(),
                null,
                await actors.CreateAsync(HttpContext, ct),
                ct
            )
        ).ToResponse(x => x.ToResponse());
        return Mutation(result, $"/api/v1/schools/{schoolId:D}/branches/{result.Resource.BranchId:D}");
    }

    /// <summary>Update branch display/address metadata with optimistic concurrency.</summary>
    [HttpPut("branches/{branchId:guid}", Name = "updateBranch")]
    public async Task<ActionResult<MutationResponse<BranchResponse>>> UpdateBranch(
        Guid schoolId,
        Guid branchId,
        UpdateBranchRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        return Ok(
            (
                await branches.SaveBranchAsync(
                    schoolId,
                    branchId,
                    operation,
                    new(request.Name, request.AddressLine, request.City, request.PostalCode, request.CountryCode),
                    request.ExpectedRevision,
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse(x => x.ToResponse())
        );
    }

    /// <summary>List only groups visible through the caller's school relationships.</summary>
    [HttpGet("groups", Name = "listGroups")]
    public async Task<ActionResult<IReadOnlyList<GroupResponse>>> Groups(Guid schoolId, CancellationToken ct)
    {
        return Ok(
            (await groups.GroupsAsync(schoolId, await actors.CreateAsync(HttpContext, ct), ct))
                .Select(x => x.ToResponse())
                .ToArray()
        );
    }

    /// <summary>Read one authorized group.</summary>
    [HttpGet("groups/{groupId:guid}", Name = "getGroup")]
    public async Task<ActionResult<GroupResponse>> Group(Guid schoolId, Guid groupId, CancellationToken ct)
    {
        return Ok(
            (await groups.GroupAsync(schoolId, groupId, await actors.CreateAsync(HttpContext, ct), ct)).ToResponse()
        );
    }

    /// <summary>Create an empty group and its initial immutable empty roster.</summary>
    [HttpPost("groups", Name = "createGroup")]
    public async Task<ActionResult<MutationResponse<GroupResponse>>> CreateGroup(
        Guid schoolId,
        CreateGroupRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        var result = (
            await groups.SaveGroupAsync(
                schoolId,
                null,
                operation,
                request.ToCommand(),
                null,
                await actors.CreateAsync(HttpContext, ct),
                ct
            )
        ).ToResponse(x => x.ToResponse());
        return Mutation(result, $"/api/v1/schools/{schoolId:D}/groups/{result.Resource.GroupId:D}");
    }

    /// <summary>Rename a group; branch, category and periods remain outside this command.</summary>
    [HttpPatch("groups/{groupId:guid}/name", Name = "renameGroup")]
    public async Task<ActionResult<MutationResponse<GroupResponse>>> RenameGroup(
        Guid schoolId,
        Guid groupId,
        RenameRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var group = (await groups.GroupAsync(schoolId, groupId, actor, ct)).ToResponse();
        return Ok(
            (
                await groups.SaveGroupAsync(
                    schoolId,
                    groupId,
                    operation,
                    new(request.Name, group.BranchId, group.CategoryCode),
                    request.ExpectedRevision,
                    actor,
                    ct
                )
            ).ToResponse(x => x.ToResponse())
        );
    }

    /// <summary>Read school-local roles; global profiles do not imply these roles.</summary>
    [HttpGet("memberships", Name = "getMemberships")]
    public async Task<ActionResult<IReadOnlyList<MembershipResponse>>> Memberships(Guid schoolId, CancellationToken ct)
    {
        return Ok(
            (await directory.MembershipsAsync(schoolId, await actors.CreateAsync(HttpContext, ct), ct))
                .Select(x => x.ToResponse())
                .ToArray()
        );
    }

    /// <summary>Read the names and role identifiers of the people of the school; current school administrator only. No contacts.</summary>
    [HttpGet("people", Name = "listSchoolPeople")]
    public async Task<ActionResult<IReadOnlyList<SchoolPersonResponse>>> People(Guid schoolId, CancellationToken ct)
    {
        return Ok(
            (await directory.PeopleAsync(schoolId, await actors.CreateAsync(HttpContext, ct), ct))
                .Select(x => x.ToResponse())
                .ToArray()
        );
    }

    /// <summary>Read a specific enrollment under self, school administrator or assigned-teacher authority.</summary>
    [HttpGet("enrollments/{enrollmentId:guid}", Name = "getEnrollment")]
    public async Task<ActionResult<EnrollmentResponse>> Enrollment(
        Guid schoolId,
        Guid enrollmentId,
        CancellationToken ct
    )
    {
        return Ok(
            (
                await enrollments.EnrollmentAsync(schoolId, enrollmentId, await actors.CreateAsync(HttpContext, ct), ct)
            ).ToResponse()
        );
    }

    /// <summary>Check actual missing school planning dependencies; absent providers never produce complete=true.</summary>
    [HttpGet("planning-inputs", Name = "getPlanningInputs")]
    public async Task<ActionResult<PlanningInputsResponse>> Planning(Guid schoolId, CancellationToken ct)
    {
        return Ok(
            (await planningInputs.PlanningAsync(schoolId, await actors.CreateAsync(HttpContext, ct), ct)).ToResponse()
        );
    }

    /// <summary>Create enrollment. Uses durable Scheduling eligibility coordination.</summary>
    [HttpPost("enrollments", Name = "createEnrollment")]
    [ProducesResponseType<SchoolChangeResponse>(200), ProducesResponseType<ProblemDetails>(503)]
    public async Task<IActionResult> CreateEnrollment(
        Guid schoolId,
        CreateEnrollmentRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        SchoolRules.EnrollmentFields(request?.StudentId, request?.LicenseCategory);
        return Ok(
            (
                await changes.ChangeAsync(
                    schoolId,
                    operation,
                    new(
                        SchoolChangeKinds.CreateEnrollment,
                        schoolId,
                        StudentId: request!.StudentId,
                        Category: request.LicenseCategory
                    ),
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );
    }

    /// <summary>Assign group/programme. Requires Scheduling coordination and verified Learning programme applicability; missing integration is absent.</summary>
    [HttpPut("enrollments/{enrollmentId:guid}/group-assignment", Name = "assignEnrollmentGroup")]
    [ProducesResponseType<SchoolChangeResponse>(200), ProducesResponseType<ProblemDetails>(503)]
    public async Task<IActionResult> AssignGroup(
        Guid schoolId,
        Guid enrollmentId,
        GroupAssignmentRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        SchoolRules.Id(request.GroupId);
        SchoolRules.Id(request.ProgramVersionId);
        SchoolRules.Revision(request.ExpectedRevision);
        return Ok(
            (
                await changes.ChangeAsync(
                    schoolId,
                    operation,
                    new(
                        SchoolChangeKinds.AssignGroup,
                        enrollmentId,
                        request.ExpectedRevision,
                        GroupId: request.GroupId,
                        ProgramVersionId: request.ProgramVersionId
                    ),
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );
    }

    /// <summary>End enrollment. No lifecycle activation without Scheduling and completion evidence where required.</summary>
    [HttpPost("enrollments/{enrollmentId:guid}/termination", Name = "endEnrollment")]
    [ProducesResponseType<SchoolChangeResponse>(200), ProducesResponseType<ProblemDetails>(503)]
    public async Task<IActionResult> EndEnrollment(
        Guid schoolId,
        Guid enrollmentId,
        StatusRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        if (request.Status is not ("Completed" or "Withdrawn" or "Transferred" or "Cancelled"))
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        SchoolRules.Revision(request.ExpectedRevision);
        return Ok(
            (
                await changes.ChangeAsync(
                    schoolId,
                    operation,
                    new(
                        SchoolChangeKinds.EndEnrollment,
                        enrollmentId,
                        request.ExpectedRevision,
                        Status: request.Status
                    ),
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );
    }

    /// <summary>End membership through durable Scheduling coordination and Learning authority invalidation.</summary>
    [HttpPost("memberships/{membershipId:guid}/termination", Name = "endMembership")]
    [ProducesResponseType<SchoolChangeResponse>(200), ProducesResponseType<ProblemDetails>(503)]
    public async Task<IActionResult> EndMembership(
        Guid schoolId,
        Guid membershipId,
        AcceptInvitationRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        SchoolRules.Revision(request.ExpectedRevision);
        return Ok(
            (
                await changes.ChangeAsync(
                    schoolId,
                    operation,
                    new(SchoolChangeKinds.EndMembership, membershipId, request.ExpectedRevision),
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );
    }

    /// <summary>Assign a teacher to a group. Activation is unavailable without Scheduling coordination.</summary>
    [HttpPost("groups/{groupId:guid}/teacher-assignments", Name = "assignTeacher")]
    [ProducesResponseType<SchoolChangeResponse>(200), ProducesResponseType<ProblemDetails>(503)]
    public async Task<IActionResult> Teacher(
        Guid schoolId,
        Guid groupId,
        TeacherAssignmentRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        SchoolRules.Id(request.TeacherId);
        SchoolRules.Revision(request.ExpectedRevision);
        return Ok(
            (
                await changes.ChangeAsync(
                    schoolId,
                    operation,
                    new(
                        SchoolChangeKinds.AssignTeacher,
                        groupId,
                        request.ExpectedRevision,
                        TeacherId: request.TeacherId
                    ),
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );
    }

    /// <summary>Change school status through durable Scheduling coordination and Learning authority invalidation.</summary>
    [HttpPost("status", Name = "changeSchoolStatus")]
    [ProducesResponseType<SchoolChangeResponse>(200), ProducesResponseType<ProblemDetails>(503)]
    public async Task<IActionResult> Status(
        Guid schoolId,
        StatusRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        if (request.Status is not ("Active" or "Inactive"))
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        SchoolRules.Revision(request.ExpectedRevision);
        return Ok(
            (
                await changes.ChangeAsync(
                    schoolId,
                    operation,
                    new(SchoolChangeKinds.SchoolStatus, schoolId, request.ExpectedRevision, Status: request.Status),
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );
    }

    /// <summary>Change branch status through durable Scheduling coordination and Learning authority invalidation.</summary>
    [HttpPost("branches/{branchId:guid}/status", Name = "changeBranchStatus")]
    [ProducesResponseType<SchoolChangeResponse>(200), ProducesResponseType<ProblemDetails>(503)]
    public async Task<IActionResult> BranchStatus(
        Guid schoolId,
        Guid branchId,
        StatusRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        if (request.Status is not ("Active" or "Inactive"))
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        SchoolRules.Revision(request.ExpectedRevision);
        return Ok(
            (
                await changes.ChangeAsync(
                    schoolId,
                    operation,
                    new(SchoolChangeKinds.BranchStatus, branchId, request.ExpectedRevision, Status: request.Status),
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );
    }

    private ActionResult<MutationResponse<T>> Mutation<T>(MutationResponse<T> result, string location)
    {
        if (result.Replayed)
        {
            return Ok(result);
        }

        return Created(location, result);
    }
}
