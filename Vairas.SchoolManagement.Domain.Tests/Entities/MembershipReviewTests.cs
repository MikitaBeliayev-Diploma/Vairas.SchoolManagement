namespace Vairas.SchoolManagement.Domain.Tests.Entities;

[TestFixture, Category("Unit")]
public sealed class MembershipReviewTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Operation = Guid.NewGuid();

    [Test]
    public void A_resolution_records_who_decided_when_and_what()
    {
        var user = Guid.NewGuid();
        var review = new MembershipReview
        {
            ReviewId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            TargetKind = "Membership",
            TargetId = Operation,
            ReasonCode = MembershipReviewReasons.MemberDeactivated,
            SubjectRole = "Teacher",
            SubjectUserId = Guid.NewGuid(),
            SourceEventId = Guid.NewGuid(),
            RaisedAt = Now.AddHours(-1),
        };

        review.Resolve(user, "Membership ended", Now);

        Assert.That(
            (review.ResolvedAt, review.ResolvedByUserId, review.ResolutionNote),
            Is.EqualTo((Now, user, "Membership ended"))
        );
    }
}
