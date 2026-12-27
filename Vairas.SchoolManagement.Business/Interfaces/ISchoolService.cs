namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The school itself: its name and the schools a user works in.</summary>
public interface ISchoolService
{
    Task<IReadOnlyList<WorkspaceDto>> WorkspacesAsync(SchoolActor actor, CancellationToken ct);

    Task<SchoolDto> GetSchoolAsync(Guid school, SchoolActor actor, CancellationToken ct);

    Task<MutationDto<SchoolDto>> RenameSchoolAsync(
        Guid school,
        Guid operation,
        RenameSchoolCommand request,
        SchoolActor actor,
        CancellationToken ct
    );

    Task RejectActivationAsync(
        Guid school,
        string target,
        Guid id,
        Guid operation,
        long? revision,
        SchoolActor actor,
        CancellationToken ct
    );
}
