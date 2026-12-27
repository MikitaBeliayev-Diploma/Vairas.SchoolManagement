namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The school and its branches.</summary>
public interface ISchoolRepository
{
    Task<School?> FindAsync(Guid schoolId, CancellationToken ct);

    Task<School?> FindActiveAsync(Guid schoolId, CancellationToken ct);

    Task<Branch?> FindBranchAsync(Guid branchId, CancellationToken ct);

    Task<Branch?> FindActiveBranchAsync(Guid branchId, CancellationToken ct);

    Task<IReadOnlyList<Branch>> ListBranchesAsync(CancellationToken ct);

    /// <summary>
    /// The schools a user has anything to do with: an invitation, a membership or, for a learner, an enrollment. It is
    /// asked outside a transaction and is the only question that looks across schools.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListIdsOfUserAsync(Guid userId, Guid? studentId, CancellationToken ct);

    void Add(Branch branch);
}
