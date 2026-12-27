namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The reviews an administrator has to resolve: members who were deactivated and identity holds.</summary>
public interface IMembershipReviewRepository
{
    Task<MembershipReview?> FindAsync(Guid reviewId, CancellationToken ct);

    /// <summary>
    /// The review an operation or event raised for an enrollment. The key is unique across schools, so the school is
    /// not part of the question; the row-level security of the database still hides the rows of other schools.
    /// </summary>
    Task<MembershipReview?> FindOfEnrollmentBySourceAsync(Guid sourceEventId, Guid enrollmentId, CancellationToken ct);

    Task<IReadOnlyList<MembershipReview>> ListAsync(bool includeResolved, CancellationToken ct);

    Task<IReadOnlyList<MembershipReview>> ListOpenOfEnrollmentsAsync(
        IReadOnlyCollection<Guid> enrollmentIds,
        CancellationToken ct
    );

    Task<IReadOnlyList<MembershipReview>> ListOpenOfEnrollmentAsync(Guid enrollmentId, CancellationToken ct);

    /// <summary>
    /// The reviews one event raised. Not limited by a school condition of its own: see FindOfEnrollmentBySourceAsync.
    /// </summary>
    Task<IReadOnlyList<MembershipReview>> ListBySourceEventAsync(Guid sourceEventId, CancellationToken ct);

    void Add(MembershipReview review);
}
