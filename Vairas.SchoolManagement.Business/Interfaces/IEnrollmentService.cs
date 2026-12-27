namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Reads of enrollments, limited to what the caller may see.</summary>
public interface IEnrollmentService
{
    Task<IReadOnlyList<EnrollmentResponse>> VisibleEnrollmentsAsync(
        Guid school,
        SchoolActor actor,
        CancellationToken ct
    );

    Task<EnrollmentResponse> EnrollmentAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct);

    Task<IReadOnlyList<EnrollmentResponse>> MyEnrollmentsAsync(SchoolActor actor, CancellationToken ct);
}
