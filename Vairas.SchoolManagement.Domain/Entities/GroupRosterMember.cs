namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class GroupRosterMember : ISchoolRow
{
    public required Guid GroupId { get; init; }
    public required Guid SchoolId { get; init; }
    public long MembershipRevision { get; set; }
    public required Guid MembershipId { get; init; }
    public required Guid EnrollmentId { get; init; }
    public required Guid StudentId { get; init; }
    public long EnrollmentRevision { get; set; }
    public EnrollmentStatus EnrollmentStatus { get; set; }
    public string CategoryCode { get; set; } = "";
    public DateTimeOffset EnrollmentStartedAt { get; set; }
    public DateTimeOffset? EnrollmentEndedAt { get; set; }
    public DateTimeOffset JoinedAt { get; set; }
    public DateTimeOffset? LeftAt { get; set; }
}
