namespace Vairas.SchoolManagement.Business.Services;

/// <summary>
/// AC-087: while the identity of an enrollment's learner is on hold, the enrollment is neither planned nor booked.
/// The refusal names no person; it tells the administrator that an identity correction is required.
/// </summary>
internal static class IdentityHolds
{
    /// <param name="administrator">Only an administrator is told that an identity is unresolved; anyone else is simply denied.</param>
    public static async Task RequireNoneAsync(
        IMembershipReviewRepository membershipReviewRepository,
        Guid school,
        Guid[] enrollments,
        bool administrator,
        CancellationToken ct
    )
    {
        if (enrollments.Length == 0)
        {
            return;
        }

        var open = await membershipReviewRepository.ListOpenOfEnrollmentsAsync(enrollments, ct);
        if (open.Any(x => MembershipReviewReasons.IdentityHolds.Contains(x.ReasonCode)))
        {
            throw administrator
                ? new ConflictException(FailureReasons.IdentityUnresolved)
                : new ForbiddenException(FailureReasons.AccessDenied);
        }
    }
}
