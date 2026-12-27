namespace Vairas.SchoolManagement.Controllers.Schools.Requests;

/// <summary>Change branch metadata without changing operational eligibility.</summary>
public sealed record UpdateBranchRequest(
    long ExpectedRevision,
    string Name,
    string? AddressLine = null,
    string? City = null,
    string? PostalCode = null,
    string? CountryCode = null
);
