namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Tells Vehicle Management what a caller may do with the vehicles of a school.</summary>
public interface IVehicleAuthorityService
{
    Task<VehicleAuthorityDto> VehicleAuthorityAsync(CheckVehicleAuthorityCommand request, CancellationToken ct);
}
