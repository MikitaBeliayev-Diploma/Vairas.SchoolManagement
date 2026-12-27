namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Invitations to join a school: issuing, reading and revoking them.</summary>
public interface IInvitationService
{
    Task<MutationResponse<InvitationResponse>> IssueAsync(
        Guid school,
        Guid operation,
        IssueInvitationRequest request,
        SchoolActor actor,
        CancellationToken ct
    );

    Task<InvitationResponse> InvitationAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct);

    Task<InvitationListResponse> SchoolInvitationsAsync(
        Guid school,
        int limit,
        string? cursor,
        SchoolActor actor,
        CancellationToken ct
    );

    Task<InvitationListResponse> MyInvitationsAsync(
        Guid? school,
        int limit,
        string? cursor,
        SchoolActor actor,
        CancellationToken ct
    );

    Task<MutationResponse<InvitationResponse>> RevokeAsync(
        Guid school,
        Guid id,
        Guid operation,
        RevokeInvitationRequest request,
        SchoolActor actor,
        CancellationToken ct
    );
}
