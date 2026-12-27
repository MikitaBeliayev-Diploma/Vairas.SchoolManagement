namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Tells User Management whether a staff profile may be created on the strength of an invitation.</summary>
public interface ISchoolProvisioningService
{
    Task<SchoolAuthorityDto> ProvisioningAsync(CheckSchoolAuthorityCommand request, CancellationToken ct);
}
