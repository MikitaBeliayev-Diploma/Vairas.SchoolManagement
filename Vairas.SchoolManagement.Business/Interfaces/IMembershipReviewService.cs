namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The reviews an administrator resolves and the identity holds they raise.</summary>
public interface IMembershipReviewService
{
    Task<IReadOnlyList<MembershipReviewResponse>> MembershipReviewsAsync(
        Guid school,
        bool includeResolved,
        SchoolActor actor,
        CancellationToken ct
    );

    Task<MembershipReviewResponse> ResolveMembershipReviewAsync(
        Guid school,
        Guid review,
        ResolveMembershipReviewRequest request,
        SchoolActor actor,
        CancellationToken ct
    );

    Task<MembershipReviewResponse> RaiseIdentityHoldAsync(
        Guid school,
        Guid enrollment,
        RaiseIdentityHoldRequest request,
        Guid operation,
        SchoolActor actor,
        CancellationToken ct
    );
}
