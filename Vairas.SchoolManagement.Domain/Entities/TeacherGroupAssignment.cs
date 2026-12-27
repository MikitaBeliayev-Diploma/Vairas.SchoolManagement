namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class TeacherGroupAssignment : ISchoolRow
{
    public required Guid AssignmentId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid TeacherId { get; init; }
    public required Guid GroupId { get; init; }
    public DateTimeOffset AssignedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public long Revision { get; set; }
    public required Guid LastOperationId { get; set; }

    public void End(DateTimeOffset now, Guid operationId)
    {
        EndedAt = now;
        Revision++;
        LastOperationId = operationId;
    }
}
