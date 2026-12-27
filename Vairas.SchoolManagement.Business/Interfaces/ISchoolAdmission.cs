namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Admits a caller to a school and answers what they may do in it.</summary>
public interface ISchoolAdmission
{
    Task<IUnitOfWorkTransaction> OpenForInvitationAsync(
        Guid school,
        SchoolActor actor,
        bool write,
        CancellationToken ct
    );

    Task<Guid?> FindValidIssuerAsync(SchoolInvitation invitation, DateTimeOffset now, CancellationToken ct);

    Task<IUnitOfWorkTransaction> OpenAsync(
        Guid school,
        SchoolActor actor,
        bool administrator,
        bool write,
        CancellationToken ct
    );

    Task<bool> HasPendingCoordinationAsync(CancellationToken ct);

    Task<SchoolMembership?> FindAdministratorAsync(Guid user, DateTimeOffset now, CancellationToken ct);

    Task<bool> CanSeeGroupAsync(Guid group, SchoolActor actor, CancellationToken ct);
}
