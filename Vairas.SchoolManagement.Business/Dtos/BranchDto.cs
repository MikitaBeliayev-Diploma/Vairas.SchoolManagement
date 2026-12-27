namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>A branch's school-owned address and metadata.</summary>
public sealed record BranchDto(
    Guid BranchId,
    Guid SchoolId,
    string Name,
    string? AddressLine,
    string? City,
    string? PostalCode,
    string? CountryCode,
    SchoolStatus Status,
    long Revision
);
