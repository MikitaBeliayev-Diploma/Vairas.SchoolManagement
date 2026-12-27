namespace Vairas.SchoolManagement.Controllers.Internal;

[Route("internal/v1")]
public sealed class InternalSchoolController(
    ISchoolProvisioningService provisioning,
    IVehicleAuthorityService vehicleAuthority,
    ISchedulingEligibilityService eligibility
) : VairasApiBaseController
{
    /// <summary>Validate exact current school/branch/administrator/teacher authority for Vehicle Management.</summary>
    [
        HttpPost("vehicle-authority/validate", Name = "validateVehicleAuthority"),
        Authorize(Policy = AuthorizationPolicies.VehicleAuthorityRead)
    ]
    public async Task<ActionResult<VehicleAuthorityResponse>> VehicleAuthority(
        VehicleAuthorityRequest request,
        CancellationToken ct
    )
    {
        return Ok((await vehicleAuthority.VehicleAuthorityAsync(request.ToCommand(), ct)).ToResponse());
    }

    /// <summary>Local-only read-only invitation/bootstrap validation for User Management; never calls UM back.</summary>
    [
        HttpPost("profile-provisioning/validate", Name = "validateProfileProvisioning"),
        Authorize(Policy = AuthorizationPolicies.ProfileProvisioning)
    ]
    public async Task<ActionResult<SchoolAuthorityResponse>> Provisioning(
        SchoolAuthorityRequest request,
        CancellationToken ct
    )
    {
        return Ok((await provisioning.ProvisioningAsync(request.ToCommand(), ct)).ToResponse());
    }

    /// <summary>Validate current school/enrollment/actor/teacher scope using authoritative global bindings.</summary>
    [
        HttpGet("enrollments/{enrollmentId:guid}/eligibility", Name = "checkEnrollmentEligibility"),
        Authorize(Policy = AuthorizationPolicies.EligibilityRead)
    ]
    public async Task<ActionResult<EligibilityResponse>> Eligibility(
        Guid enrollmentId,
        Guid schoolId,
        Guid actingUserId,
        Guid teacherId,
        CancellationToken ct
    )
    {
        return Ok(
            (await eligibility.EligibilityAsync(schoolId, enrollmentId, actingUserId, teacherId, ct)).ToResponse()
        );
    }

    /// <summary>Return the exact retained roster revision for a full lesson interval; never substitute current roster.</summary>
    [
        HttpGet("groups/{groupId:guid}/participants", Name = "getGroupParticipants"),
        Authorize(Policy = AuthorizationPolicies.ParticipantsRead)
    ]
    public async Task<ActionResult<ParticipantsResponse>> Participants(
        Guid groupId,
        Guid schoolId,
        long? membershipRevision,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct
    )
    {
        return Ok(
            (await eligibility.ParticipantsAsync(schoolId, groupId, membershipRevision, from, to, ct)).ToResponse()
        );
    }
}
