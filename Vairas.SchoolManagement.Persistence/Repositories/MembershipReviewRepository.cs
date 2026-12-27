namespace Vairas.SchoolManagement.Persistence.Repositories;

public sealed class MembershipReviewRepository(SchoolDbContext db) : IMembershipReviewRepository
{
    public Task<MembershipReview?> FindAsync(Guid reviewId, CancellationToken ct)
    {
        return db.OfSchool<MembershipReview>().SingleOrDefaultAsync(x => x.ReviewId == reviewId, ct);
    }

    public Task<MembershipReview?> FindOfEnrollmentBySourceAsync(
        Guid sourceEventId,
        Guid enrollmentId,
        CancellationToken ct
    )
    {
        return db.MembershipReviews.SingleOrDefaultAsync(
            x => x.SourceEventId == sourceEventId && x.TargetKind == "Enrollment" && x.TargetId == enrollmentId,
            ct
        );
    }

    public async Task<IReadOnlyList<MembershipReview>> ListAsync(bool includeResolved, CancellationToken ct)
    {
        return await db.OfSchool<MembershipReview>()
            .Where(x => includeResolved || x.ResolvedAt == null)
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<MembershipReview>> ListOpenOfEnrollmentsAsync(
        IReadOnlyCollection<Guid> enrollmentIds,
        CancellationToken ct
    )
    {
        return await db.OfSchool<MembershipReview>()
            .Where(x => x.TargetKind == "Enrollment" && enrollmentIds.Contains(x.TargetId) && x.ResolvedAt == null)
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<MembershipReview>> ListOpenOfEnrollmentAsync(
        Guid enrollmentId,
        CancellationToken ct
    )
    {
        return await db.OfSchool<MembershipReview>()
            .Where(x => x.TargetKind == "Enrollment" && x.TargetId == enrollmentId && x.ResolvedAt == null)
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<MembershipReview>> ListBySourceEventAsync(Guid sourceEventId, CancellationToken ct)
    {
        return await db.MembershipReviews.Where(x => x.SourceEventId == sourceEventId).ToArrayAsync(ct);
    }

    public void Add(MembershipReview review)
    {
        db.MembershipReviews.Add(review);
    }
}
