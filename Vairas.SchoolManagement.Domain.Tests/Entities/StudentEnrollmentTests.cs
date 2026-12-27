namespace Vairas.SchoolManagement.Domain.Tests.Entities;

[TestFixture, Category("Unit")]
public sealed class StudentEnrollmentTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Operation = Guid.NewGuid();

    private static StudentEnrollment Enrollment()
    {
        return new StudentEnrollment
        {
            EnrollmentId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            CategoryCode = "B",
            StartedAt = Now.AddDays(-30),
            Status = EnrollmentStatus.Active,
            StatusChangedAt = Now.AddDays(-30),
            Revision = 1,
            LastOperationId = Guid.NewGuid(),
        };
    }

    [TestCase(EnrollmentStatus.Completed)]
    [TestCase(EnrollmentStatus.Withdrawn)]
    [TestCase(EnrollmentStatus.Transferred)]
    [TestCase(EnrollmentStatus.Cancelled)]
    public void An_enrollment_ends_in_the_given_status_at_one_moment(EnrollmentStatus status)
    {
        var enrollment = Enrollment();

        enrollment.End(status, Now, Operation);

        Assert.Multiple(() =>
        {
            Assert.That(enrollment.Status, Is.EqualTo(status));
            Assert.That((enrollment.EndedAt, enrollment.StatusChangedAt), Is.EqualTo((Now, Now)));
            Assert.That((enrollment.Revision, enrollment.LastOperationId), Is.EqualTo((2L, Operation)));
        });
    }

    [Test]
    public void A_group_change_moves_the_enrollment_without_ending_it()
    {
        var enrollment = Enrollment();

        enrollment.MarkChanged(Operation);

        Assert.That(
            (enrollment.Status, enrollment.EndedAt, enrollment.Revision, enrollment.LastOperationId),
            Is.EqualTo((EnrollmentStatus.Active, (DateTimeOffset?)null, 2L, Operation))
        );
    }
}
