namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Admits a caller to a school and answers what they may do in it.</summary>
public interface ISchoolAdmission
{
    Task<IUnitOfWorkTransaction> InvitationScope(Guid school, SchoolActor actor, bool write, CancellationToken ct);

    Task<Guid?> ValidIssuerAsync(SchoolInvitation i, DateTimeOffset now, CancellationToken ct);

    Task<IUnitOfWorkTransaction> Open(Guid school, SchoolActor actor, bool admin, bool write, CancellationToken ct);

    Task<bool> HasPendingCoordinationAsync(Guid school, CancellationToken ct);

    Task<SchoolMembership?> Admin(Guid school, Guid user, DateTimeOffset now, CancellationToken ct);

    Task<bool> CanGroup(Guid school, Guid group, SchoolActor actor, CancellationToken ct);
}
