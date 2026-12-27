namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The enrollments of learners and the history of their status.</summary>
public interface IEnrollmentRepository
{
    Task<StudentEnrollment?> FindAsync(Guid enrollmentId, CancellationToken ct);

    Task<IReadOnlyList<StudentEnrollment>> ListAsync(CancellationToken ct);

    Task<IReadOnlyList<StudentEnrollment>> ListByIdsAsync(
        IReadOnlyCollection<Guid> enrollmentIds,
        CancellationToken ct
    );

    Task<IReadOnlyList<StudentEnrollment>> ListActiveByIdsAsync(
        IReadOnlyCollection<Guid> enrollmentIds,
        CancellationToken ct
    );

    Task<IReadOnlyList<StudentEnrollment>> ListActiveAsync(CancellationToken ct);

    Task<IReadOnlyList<StudentEnrollment>> ListOfStudentAsync(Guid studentId, CancellationToken ct);

    Task<IReadOnlyList<StudentEnrollment>> ListActiveOfStudentAsync(Guid studentId, CancellationToken ct);

    Task<IReadOnlyList<StudentEnrollment>> ListActiveOfStudentInCategoryAsync(
        Guid studentId,
        string categoryCode,
        CancellationToken ct
    );

    void Add(StudentEnrollment enrollment);

    void Add(EnrollmentStatusHistory history);
}
