using Vairas.SchoolManagement.Domain;

namespace Vairas.SchoolManagement.Business;

/// <summary>
/// AC-087: while the identity of an enrollment's learner is on hold, the enrollment is neither planned nor booked.
/// The refusal names no person; it tells the administrator that an identity correction is required.
/// </summary>
internal static class IdentityHolds
{
    /// <param name="administrator">Only an administrator is told that an identity is unresolved; anyone else is simply denied.</param>
    public static async Task RequireNoneAsync(
        ISchoolSession s,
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

        var open = await s.ListAsync<MembershipReview>(
            x =>
                x.SchoolId == school
                && x.TargetKind == "Enrollment"
                && enrollments.Contains(x.TargetId)
                && x.ResolvedAt == null,
            ct
        );
        if (open.Any(x => SchoolService.IdentityHoldReasons.Contains(x.ReasonCode)))
        {
            throw administrator
                ? new ConflictException(FailureReasons.IdentityUnresolved)
                : new ForbiddenException(FailureReasons.AccessDenied);
        }
    }
}
