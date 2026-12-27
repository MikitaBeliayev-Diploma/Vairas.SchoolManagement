namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class StudentEnrollment : ISchoolRow
{
    public required Guid EnrollmentId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid StudentId { get; init; }
    public string CategoryCode { get; set; } = "";
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public EnrollmentStatus Status { get; set; }
    public DateTimeOffset StatusChangedAt { get; set; }
    public long Revision { get; set; }
    public required Guid LastOperationId { get; set; }

    /// <summary>Ends the enrollment in the given status: completed, withdrawn, transferred or cancelled.</summary>
    public void End(EnrollmentStatus status, DateTimeOffset now, Guid operationId)
    {
        Status = status;
        EndedAt = now;
        StatusChangedAt = now;
        Revision++;
        LastOperationId = operationId;
    }

    /// <summary>Moves the enrollment to its next revision: its group changed.</summary>
    public void MarkChanged(Guid operationId)
    {
        Revision++;
        LastOperationId = operationId;
    }
}
