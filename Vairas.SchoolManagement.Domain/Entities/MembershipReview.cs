namespace Vairas.SchoolManagement.Domain.Entities;

/// <summary>
/// Administrator work item raised when a member or enrolled student was globally deactivated in User Management.
/// It never ends the membership or enrollment: ending them is an eligibility change that must go through Scheduling
/// coordination, so the administrator decides and then records the resolution once.
/// </summary>
public sealed class MembershipReview : ISchoolRow
{
    public required Guid ReviewId { get; init; }
    public required Guid SchoolId { get; init; }

    /// <summary>Membership or Enrollment.</summary>
    public string TargetKind { get; set; } = "";
    public required Guid TargetId { get; init; }
    public string ReasonCode { get; set; } = "";

    /// <summary>Student, Teacher or Administrator.</summary>
    public string SubjectRole { get; set; } = "";
    public required Guid SubjectUserId { get; init; }
    public required Guid SourceEventId { get; init; }
    public DateTimeOffset RaisedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public Guid? ResolvedByUserId { get; set; }
    public string? ResolutionNote { get; set; }

    /// <summary>Recorded once: who looked at the item, when, and what they decided.</summary>
    public void Resolve(Guid userId, string note, DateTimeOffset now)
    {
        ResolvedAt = now;
        ResolvedByUserId = userId;
        ResolutionNote = note;
    }
}
