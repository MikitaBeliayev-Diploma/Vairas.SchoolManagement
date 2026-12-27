namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The branches of a school.</summary>
public interface IBranchService
{
    Task<IReadOnlyList<BranchDto>> BranchesAsync(Guid school, SchoolActor actor, CancellationToken ct);

    Task<BranchDto> BranchAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct);

    Task<MutationDto<BranchDto>> SaveBranchAsync(
        Guid school,
        Guid? id,
        Guid operation,
        SaveBranchCommand request,
        long? expected,
        SchoolActor actor,
        CancellationToken ct
    );
}
