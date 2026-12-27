namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The training groups of a school.</summary>
public interface ITrainingGroupService
{
    Task<IReadOnlyList<GroupDto>> GroupsAsync(Guid school, SchoolActor actor, CancellationToken ct);

    Task<GroupDto> GroupAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct);

    Task<MutationDto<GroupDto>> SaveGroupAsync(
        Guid school,
        Guid? id,
        Guid operation,
        SaveGroupCommand request,
        long? expected,
        SchoolActor actor,
        CancellationToken ct
    );
}
