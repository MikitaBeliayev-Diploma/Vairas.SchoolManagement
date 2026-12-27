namespace Vairas.SchoolManagement.Business.Mappings;

public static class BranchMappings
{
    public static BranchDto ToDto(this Branch branch)
    {
        return new(
            branch.BranchId,
            branch.SchoolId,
            branch.Name,
            branch.AddressLine,
            branch.City,
            branch.PostalCode,
            branch.CountryCode,
            branch.Status,
            branch.Revision
        );
    }
}
