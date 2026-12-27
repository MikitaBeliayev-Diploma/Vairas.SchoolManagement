namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Invitations to join a school: issuing, reading and revoking them.</summary>
public interface IInvitationService
{
    Task<MutationDto<InvitationDto>> IssueAsync(
        Guid school,
        Guid operation,
        IssueInvitationCommand request,
        SchoolActor actor,
        CancellationToken ct
    );

    Task<InvitationDto> InvitationAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct);

    Task<InvitationListDto> SchoolInvitationsAsync(
        Guid school,
        int limit,
        string? cursor,
        SchoolActor actor,
        CancellationToken ct
    );

    Task<InvitationListDto> MyInvitationsAsync(
        Guid? school,
        int limit,
        string? cursor,
        SchoolActor actor,
        CancellationToken ct
    );

    Task<MutationDto<InvitationDto>> RevokeAsync(
        Guid school,
        Guid id,
        Guid operation,
        RevokeInvitationCommand request,
        SchoolActor actor,
        CancellationToken ct
    );
}
