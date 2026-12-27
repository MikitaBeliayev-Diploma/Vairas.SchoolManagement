namespace Vairas.SchoolManagement.Controllers.MembershipReviews;

[Authorize(Policy = AuthorizationPolicies.SchoolEntry), Route("api/v1/schools/{schoolId:guid}/membership-reviews")]
public sealed class MembershipReviewsController(IMembershipReviewService reviews, ISchoolActorFactory actors)
    : VairasApiBaseController
{
    /// <summary>List memberships and enrollments an administrator must review because the user's account was deactivated.</summary>
    [HttpGet(Name = "listMembershipReviews")]
    public async Task<ActionResult<IReadOnlyList<MembershipReviewResponse>>> List(
        Guid schoolId,
        bool includeResolved,
        CancellationToken ct
    )
    {
        return Ok(
            (
                await reviews.MembershipReviewsAsync(
                    schoolId,
                    includeResolved,
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            )
                .Select(x => x.ToResponse())
                .ToArray()
        );
    }

    /// <summary>
    /// Put an enrollment on hold because the identity of its learner is unverified, ambiguous or a suspected duplicate.
    /// Planning and booking for the enrollment are refused until the hold is resolved.
    /// </summary>
    [HttpPost(
        "/api/v1/schools/{schoolId:guid}/enrollments/{enrollmentId:guid}/identity-holds",
        Name = "raiseEnrollmentIdentityHold"
    )]
    public async Task<ActionResult<MembershipReviewResponse>> Hold(
        Guid schoolId,
        Guid enrollmentId,
        RaiseIdentityHoldRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] Guid operation,
        CancellationToken ct
    )
    {
        return Ok(
            (
                await reviews.RaiseIdentityHoldAsync(
                    schoolId,
                    enrollmentId,
                    request.ToCommand(),
                    operation,
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );
    }

    /// <summary>Record the administrator's decision once; end the membership or enrollment through its own coordinated command first.</summary>
    [HttpPost("{reviewId:guid}/resolution", Name = "resolveMembershipReview")]
    public async Task<ActionResult<MembershipReviewResponse>> Resolve(
        Guid schoolId,
        Guid reviewId,
        ResolveMembershipReviewRequest request,
        CancellationToken ct
    )
    {
        return Ok(
            (
                await reviews.ResolveMembershipReviewAsync(
                    schoolId,
                    reviewId,
                    request.ToCommand(),
                    await actors.CreateAsync(HttpContext, ct),
                    ct
                )
            ).ToResponse()
        );
    }
}
