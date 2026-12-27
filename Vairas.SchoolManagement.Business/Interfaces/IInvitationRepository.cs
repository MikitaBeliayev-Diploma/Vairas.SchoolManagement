namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The invitations to join a school.</summary>
public interface IInvitationRepository
{
    Task<SchoolInvitation?> FindAsync(Guid invitationId, CancellationToken ct);

    Task<SchoolInvitation?> FindOfTargetAsync(Guid invitationId, Guid targetUserId, CancellationToken ct);

    Task<SchoolInvitation?> FindOfTargetInRoleAsync(
        Guid invitationId,
        Guid targetUserId,
        SchoolRole role,
        CancellationToken ct
    );

    /// <summary>The next invitations of the school in the order they were created.</summary>
    Task<IReadOnlyList<SchoolInvitation>> ListPageAsync(int take, InvitationCursor? after, CancellationToken ct);

    /// <summary>The next invitations of the school addressed to the user, in the order they were created.</summary>
    Task<IReadOnlyList<SchoolInvitation>> ListPageOfTargetAsync(
        Guid targetUserId,
        int take,
        InvitationCursor? after,
        CancellationToken ct
    );

    void Add(SchoolInvitation invitation);
}
