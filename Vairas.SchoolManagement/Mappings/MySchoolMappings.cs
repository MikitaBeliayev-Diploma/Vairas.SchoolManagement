namespace Vairas.SchoolManagement.Mappings;

/// <summary>Between the HTTP contract and the business layer.</summary>
public static class MySchoolMappings
{
    public static WorkspaceResponse ToResponse(this WorkspaceDto dto)
    {
        return new(dto.SchoolId, dto.Name, dto.Roles, dto.Permissions);
    }
}
