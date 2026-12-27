namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Reads of enrollments, limited to what the caller may see.</summary>
public interface IEnrollmentService
{
    Task<IReadOnlyList<EnrollmentDto>> VisibleEnrollmentsAsync(Guid school, SchoolActor actor, CancellationToken ct);

    Task<EnrollmentDto> EnrollmentAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct);

    Task<IReadOnlyList<EnrollmentDto>> MyEnrollmentsAsync(SchoolActor actor, CancellationToken ct);
}
