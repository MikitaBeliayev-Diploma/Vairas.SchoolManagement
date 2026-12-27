namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Create a school branch with optional address.</summary>
public sealed record SaveBranchCommand(
    string Name,
    string? AddressLine = null,
    string? City = null,
    string? PostalCode = null,
    string? CountryCode = null
);
