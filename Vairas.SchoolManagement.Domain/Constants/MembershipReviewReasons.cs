namespace Vairas.SchoolManagement.Domain.Constants;

/// <summary>The reasons a membership review states. They are stored with the review.</summary>
public static class MembershipReviewReasons
{
    /// <summary>The member was deactivated in User Management while still a member or enrolled.</summary>
    public const string MemberDeactivated = "MemberDeactivated";

    /// <summary>The reasons an identity hold may state. Each blocks planning and booking for the enrollment until resolved.</summary>
    public static readonly IReadOnlySet<string> IdentityHolds = new HashSet<string>(StringComparer.Ordinal)
    {
        "IDENTITY_UNVERIFIED",
        "IDENTITY_AMBIGUOUS",
        "IDENTITY_DUPLICATE_SUSPECTED",
    };
}
