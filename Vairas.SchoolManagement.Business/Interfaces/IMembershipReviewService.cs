namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The reviews an administrator resolves and the identity holds they raise.</summary>
public interface IMembershipReviewService
{
    Task<IReadOnlyList<MembershipReviewDto>> MembershipReviewsAsync(
        Guid school,
        bool includeResolved,
        SchoolActor actor,
        CancellationToken ct
    );

    Task<MembershipReviewDto> ResolveMembershipReviewAsync(
        Guid school,
        Guid review,
        ResolveMembershipReviewCommand request,
        SchoolActor actor,
        CancellationToken ct
    );

    Task<MembershipReviewDto> RaiseIdentityHoldAsync(
        Guid school,
        Guid enrollment,
        RaiseIdentityHoldCommand request,
        Guid operation,
        SchoolActor actor,
        CancellationToken ct
    );
}
