namespace Vairas.SchoolManagement.Persistence.Repositories;

public sealed class EnrollmentRepository(SchoolDbContext db) : IEnrollmentRepository
{
    public Task<StudentEnrollment?> FindAsync(Guid enrollmentId, CancellationToken ct)
    {
        return db.OfSchool<StudentEnrollment>().SingleOrDefaultAsync(x => x.EnrollmentId == enrollmentId, ct);
    }

    public async Task<IReadOnlyList<StudentEnrollment>> ListAsync(CancellationToken ct)
    {
        return await db.OfSchool<StudentEnrollment>().ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StudentEnrollment>> ListByIdsAsync(
        IReadOnlyCollection<Guid> enrollmentIds,
        CancellationToken ct
    )
    {
        return await db.OfSchool<StudentEnrollment>()
            .Where(x => enrollmentIds.Contains(x.EnrollmentId))
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StudentEnrollment>> ListActiveByIdsAsync(
        IReadOnlyCollection<Guid> enrollmentIds,
        CancellationToken ct
    )
    {
        return await db.OfSchool<StudentEnrollment>()
            .Where(x => enrollmentIds.Contains(x.EnrollmentId) && x.Status == EnrollmentStatus.Active)
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StudentEnrollment>> ListActiveAsync(CancellationToken ct)
    {
        return await db.OfSchool<StudentEnrollment>().Where(x => x.Status == EnrollmentStatus.Active).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StudentEnrollment>> ListOfStudentAsync(Guid studentId, CancellationToken ct)
    {
        return await db.OfSchool<StudentEnrollment>().Where(x => x.StudentId == studentId).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StudentEnrollment>> ListActiveOfStudentAsync(Guid studentId, CancellationToken ct)
    {
        return await db.OfSchool<StudentEnrollment>()
            .Where(x => x.StudentId == studentId && x.Status == EnrollmentStatus.Active)
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StudentEnrollment>> ListActiveOfStudentInCategoryAsync(
        Guid studentId,
        string categoryCode,
        CancellationToken ct
    )
    {
        return await db.OfSchool<StudentEnrollment>()
            .Where(x =>
                x.StudentId == studentId && x.CategoryCode == categoryCode && x.Status == EnrollmentStatus.Active
            )
            .ToArrayAsync(ct);
    }

    public void Add(StudentEnrollment enrollment)
    {
        db.StudentEnrollments.Add(enrollment);
    }

    public void Add(EnrollmentStatusHistory history)
    {
        db.EnrollmentStatusHistory.Add(history);
    }
}
