namespace Vairas.SchoolManagement.Domain.Entities;

public sealed class Branch : ISchoolRow
{
    public required Guid BranchId { get; init; }
    public required Guid SchoolId { get; init; }
    public string Name { get; set; } = "";
    public string? AddressLine { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? CountryCode { get; set; }
    public SchoolStatus Status { get; set; }
    public long Revision { get; set; }
    public required Guid LastOperationId { get; set; }

    public void Change(
        string name,
        string? addressLine,
        string? city,
        string? postalCode,
        string? countryCode,
        Guid operationId
    )
    {
        Name = name;
        AddressLine = addressLine;
        City = city;
        PostalCode = postalCode;
        CountryCode = countryCode;
        Revision++;
        LastOperationId = operationId;
    }

    public void ChangeStatus(SchoolStatus status, Guid operationId)
    {
        Status = status;
        Revision++;
        LastOperationId = operationId;
    }
}
