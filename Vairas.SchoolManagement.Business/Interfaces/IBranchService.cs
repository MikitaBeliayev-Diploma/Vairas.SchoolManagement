namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The branches of a school.</summary>
public interface IBranchService
{
    Task<IReadOnlyList<BranchResponse>> BranchesAsync(Guid school, SchoolActor actor, CancellationToken ct);

    Task<BranchResponse> BranchAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct);

    Task<MutationResponse<BranchResponse>> SaveBranchAsync(
        Guid school,
        Guid? id,
        Guid operation,
        CreateBranchRequest request,
        long? expected,
        SchoolActor actor,
        CancellationToken ct
    );
}
