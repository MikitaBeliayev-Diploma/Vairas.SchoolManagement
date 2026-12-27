namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class EnrollmentStatusHistory : ISchoolRow
{
    public required Guid EnrollmentId { get; init; }
    public required Guid SchoolId { get; init; }
    public long EnrollmentRevision { get; set; }
    public EnrollmentStatus? FromStatus { get; set; }
    public EnrollmentStatus ToStatus { get; set; }
    public DateTimeOffset EffectiveAt { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public required Guid OperationId { get; init; }
    public Guid? CompletionEvidenceId { get; set; }
    public long? CompletionDependencyRevision { get; set; }
    public DateTimeOffset? CompletionVerifiedAt { get; set; }
}
