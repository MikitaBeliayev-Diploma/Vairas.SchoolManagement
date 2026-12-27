namespace Vairas.SchoolManagement.Persistence.Repositories;

public sealed class MembershipRepository(SchoolDbContext db) : IMembershipRepository
{
    public Task<SchoolMembership?> FindAsync(Guid membershipId, CancellationToken ct)
    {
        return db.OfSchool<SchoolMembership>().SingleOrDefaultAsync(x => x.MembershipId == membershipId, ct);
    }

    public async Task<IReadOnlyList<SchoolMembership>> ListAsync(CancellationToken ct)
    {
        return await db.OfSchool<SchoolMembership>().ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<SchoolMembership>> ListInRoleAsync(SchoolRole role, CancellationToken ct)
    {
        return await db.OfSchool<SchoolMembership>().Where(x => x.Role == role).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<SchoolMembership>> ListOfUserAsync(Guid userId, CancellationToken ct)
    {
        return await db.OfSchool<SchoolMembership>().Where(x => x.UserId == userId).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<SchoolMembership>> ListOfUserInRoleAsync(
        Guid userId,
        SchoolRole role,
        CancellationToken ct
    )
    {
        return await db.OfSchool<SchoolMembership>().Where(x => x.UserId == userId && x.Role == role).ToArrayAsync(ct);
    }

    public Task<MembershipPermissionGrant?> FindGrantAsync(Guid grantId, CancellationToken ct)
    {
        return db.OfSchool<MembershipPermissionGrant>().SingleOrDefaultAsync(x => x.GrantId == grantId, ct);
    }

    public Task<MembershipPermissionGrant?> FindOpenGrantAsync(Guid grantId, CancellationToken ct)
    {
        return db.OfSchool<MembershipPermissionGrant>()
            .SingleOrDefaultAsync(x => x.GrantId == grantId && x.EndedAt == null, ct);
    }

    public async Task<IReadOnlyList<MembershipPermissionGrant>> ListGrantsAsync(
        IReadOnlyCollection<Guid> membershipIds,
        CancellationToken ct
    )
    {
        return await db.OfSchool<MembershipPermissionGrant>()
            .Where(x => membershipIds.Contains(x.MembershipId))
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<MembershipPermissionGrant>> ListGrantsOfPermissionAsync(
        IReadOnlyCollection<Guid> membershipIds,
        Permission permission,
        CancellationToken ct
    )
    {
        return await db.OfSchool<MembershipPermissionGrant>()
            .Where(x => membershipIds.Contains(x.MembershipId) && x.Permission == permission)
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<MembershipPermissionGrant>> ListOpenGrantsAsync(
        Guid membershipId,
        CancellationToken ct
    )
    {
        return await db.OfSchool<MembershipPermissionGrant>()
            .Where(x => x.MembershipId == membershipId && x.EndedAt == null)
            .ToArrayAsync(ct);
    }

    public void Add(SchoolMembership membership)
    {
        db.SchoolMemberships.Add(membership);
    }

    public void Add(MembershipPermissionGrant grant)
    {
        db.MembershipPermissionGrants.Add(grant);
    }
}
