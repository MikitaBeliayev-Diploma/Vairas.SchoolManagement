namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The training groups of a school.</summary>
public interface ITrainingGroupService
{
    Task<IReadOnlyList<GroupResponse>> GroupsAsync(Guid school, SchoolActor actor, CancellationToken ct);

    Task<GroupResponse> GroupAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct);

    Task<MutationResponse<GroupResponse>> SaveGroupAsync(
        Guid school,
        Guid? id,
        Guid operation,
        CreateGroupRequest request,
        long? expected,
        SchoolActor actor,
        CancellationToken ct
    );
}
