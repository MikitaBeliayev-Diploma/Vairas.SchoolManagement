namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Accepting an invitation, which makes the invited user a member of the school.</summary>
public interface IInvitationAcceptanceService
{
    Task<AcceptanceResponse> AcceptAsync(
        Guid school,
        Guid id,
        Guid operation,
        AcceptInvitationRequest request,
        SchoolActor actor,
        CancellationToken ct
    );
}
