namespace Vairas.SchoolManagement.Persistence.Repositories;

public sealed class SchoolRepository(SchoolDbContext db) : ISchoolRepository
{
    public Task<School?> FindAsync(Guid schoolId, CancellationToken ct)
    {
        return db.Schools.SingleOrDefaultAsync(x => x.SchoolId == schoolId, ct);
    }

    public Task<School?> FindActiveAsync(Guid schoolId, CancellationToken ct)
    {
        return db.Schools.SingleOrDefaultAsync(x => x.SchoolId == schoolId && x.Status == SchoolStatus.Active, ct);
    }

    public Task<Branch?> FindBranchAsync(Guid branchId, CancellationToken ct)
    {
        return db.OfSchool<Branch>().SingleOrDefaultAsync(x => x.BranchId == branchId, ct);
    }

    public Task<Branch?> FindActiveBranchAsync(Guid branchId, CancellationToken ct)
    {
        return db.OfSchool<Branch>()
            .SingleOrDefaultAsync(x => x.BranchId == branchId && x.Status == SchoolStatus.Active, ct);
    }

    public async Task<IReadOnlyList<Branch>> ListBranchesAsync(CancellationToken ct)
    {
        return await db.OfSchool<Branch>().ToArrayAsync(ct);
    }

    /// <summary>The function runs with the rights of its owner, so it can read the rows of every school.</summary>
    public async Task<IReadOnlyList<Guid>> ListIdsOfUserAsync(Guid userId, Guid? studentId, CancellationToken ct)
    {
        return await db
            .Database.SqlQuery<Guid>(
                $"""SELECT school_id AS "Value" FROM public.school_self_discovery({userId},{studentId})"""
            )
            .ToArrayAsync(ct);
    }

    public void Add(Branch branch)
    {
        db.Branches.Add(branch);
    }
}
