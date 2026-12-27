namespace Vairas.SchoolManagement.Persistence.Repositories;

public sealed class InvitationRepository(SchoolDbContext db) : IInvitationRepository
{
    public Task<SchoolInvitation?> FindAsync(Guid invitationId, CancellationToken ct)
    {
        return db.OfSchool<SchoolInvitation>().SingleOrDefaultAsync(x => x.InvitationId == invitationId, ct);
    }

    public Task<SchoolInvitation?> FindOfTargetAsync(Guid invitationId, Guid targetUserId, CancellationToken ct)
    {
        return db.OfSchool<SchoolInvitation>()
            .SingleOrDefaultAsync(x => x.InvitationId == invitationId && x.TargetUserId == targetUserId, ct);
    }

    public Task<SchoolInvitation?> FindOfTargetInRoleAsync(
        Guid invitationId,
        Guid targetUserId,
        SchoolRole role,
        CancellationToken ct
    )
    {
        return db.OfSchool<SchoolInvitation>()
            .SingleOrDefaultAsync(
                x => x.InvitationId == invitationId && x.TargetUserId == targetUserId && x.Role == role,
                ct
            );
    }

    public async Task<IReadOnlyList<SchoolInvitation>> ListPageAsync(
        int take,
        InvitationCursor? after,
        CancellationToken ct
    )
    {
        var query = db.OfSchool<SchoolInvitation>();
        if (after is not null)
        {
            query = query.Where(x =>
                x.CreatedAt > after.Created || x.CreatedAt == after.Created && x.InvitationId.CompareTo(after.Id) > 0
            );
        }

        return await query.OrderBy(x => x.CreatedAt).ThenBy(x => x.InvitationId).Take(take).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<SchoolInvitation>> ListPageOfTargetAsync(
        Guid targetUserId,
        int take,
        InvitationCursor? after,
        CancellationToken ct
    )
    {
        return await PageOfTarget(db, db.SchoolId, targetUserId, take, after).ToArrayAsync(ct);
    }

    /// <summary>
    /// A row comparison has no equivalent in EF Core, so the page is raw SQL. PostgreSQL orders uuid values the way
    /// Guid.CompareTo does (unsigned RFC fields), so this keyset and the merge of the pages of several schools in
    /// the service use the same order.
    /// </summary>
    internal static IQueryable<SchoolInvitation> PageOfTarget(
        SchoolDbContext db,
        Guid schoolId,
        Guid targetUserId,
        int take,
        InvitationCursor? after
    )
    {
        if (take is < 1 or > 101)
        {
            throw new ArgumentOutOfRangeException(nameof(take));
        }

        return after is null
            ? db
                .SchoolInvitations.FromSql(
                    $"""
                    SELECT * FROM school_invitation
                    WHERE school_id={schoolId} AND target_user_id={targetUserId}
                    ORDER BY created_at,school_id,invitation_id LIMIT {take}
                    """
                )
                .AsNoTracking()
            : db
                .SchoolInvitations.FromSql(
                    $"""
                    SELECT * FROM school_invitation
                    WHERE school_id={schoolId} AND target_user_id={targetUserId}
                      AND (created_at,school_id,invitation_id)>({after.Created},{after.School},{after.Id})
                    ORDER BY created_at,school_id,invitation_id LIMIT {take}
                    """
                )
                .AsNoTracking();
    }

    public void Add(SchoolInvitation invitation)
    {
        db.SchoolInvitations.Add(invitation);
    }
}
