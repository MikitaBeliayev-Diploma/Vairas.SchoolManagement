namespace Vairas.SchoolManagement.Controllers.Schools.Requests;

/// <summary>Create a school branch with optional address.</summary>
public sealed record CreateBranchRequest(
    string Name,
    string? AddressLine = null,
    string? City = null,
    string? PostalCode = null,
    string? CountryCode = null
);
