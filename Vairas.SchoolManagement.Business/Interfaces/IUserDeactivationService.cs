namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Reacts to a user deactivated in User Management.</summary>
public interface IUserDeactivationService
{
    Task<DeactivationOutcomeDto> ConsumeUserDeactivatedAsync(UserDeactivatedEvent message, CancellationToken ct);
}
