namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The memberships of a school and the permissions granted to them.</summary>
public interface IMembershipRepository
{
    Task<SchoolMembership?> FindAsync(Guid membershipId, CancellationToken ct);

    /// <summary>Every membership the school ever had, ended ones included.</summary>
    Task<IReadOnlyList<SchoolMembership>> ListAsync(CancellationToken ct);

    Task<IReadOnlyList<SchoolMembership>> ListInRoleAsync(SchoolRole role, CancellationToken ct);

    Task<IReadOnlyList<SchoolMembership>> ListOfUserAsync(Guid userId, CancellationToken ct);

    Task<IReadOnlyList<SchoolMembership>> ListOfUserInRoleAsync(Guid userId, SchoolRole role, CancellationToken ct);

    Task<MembershipPermissionGrant?> FindGrantAsync(Guid grantId, CancellationToken ct);

    Task<MembershipPermissionGrant?> FindOpenGrantAsync(Guid grantId, CancellationToken ct);

    Task<IReadOnlyList<MembershipPermissionGrant>> ListGrantsAsync(
        IReadOnlyCollection<Guid> membershipIds,
        CancellationToken ct
    );

    Task<IReadOnlyList<MembershipPermissionGrant>> ListGrantsOfPermissionAsync(
        IReadOnlyCollection<Guid> membershipIds,
        Permission permission,
        CancellationToken ct
    );

    Task<IReadOnlyList<MembershipPermissionGrant>> ListOpenGrantsAsync(Guid membershipId, CancellationToken ct);

    void Add(SchoolMembership membership);

    void Add(MembershipPermissionGrant grant);
}
