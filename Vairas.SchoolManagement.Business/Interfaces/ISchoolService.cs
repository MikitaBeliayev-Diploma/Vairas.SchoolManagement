namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The school itself: its name and the schools a user works in.</summary>
public interface ISchoolService
{
    Task<IReadOnlyList<WorkspaceResponse>> WorkspacesAsync(SchoolActor actor, CancellationToken ct);

    Task<SchoolResponse> GetSchoolAsync(Guid school, SchoolActor actor, CancellationToken ct);

    Task<MutationResponse<SchoolResponse>> RenameSchoolAsync(
        Guid school,
        Guid operation,
        RenameRequest request,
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
