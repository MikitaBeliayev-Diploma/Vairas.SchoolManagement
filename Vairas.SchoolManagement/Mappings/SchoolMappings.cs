namespace Vairas.SchoolManagement.Mappings;

/// <summary>Between the HTTP contract and the business layer.</summary>
public static class SchoolMappings
{
    public static BranchResponse ToResponse(this BranchDto dto)
    {
        return new(
            dto.BranchId,
            dto.SchoolId,
            dto.Name,
            dto.AddressLine,
            dto.City,
            dto.PostalCode,
            dto.CountryCode,
            dto.Status,
            dto.Revision
        );
    }

    public static SaveBranchCommand ToCommand(this CreateBranchRequest request)
    {
        return new(request.Name, request.AddressLine, request.City, request.PostalCode, request.CountryCode);
    }

    public static SaveGroupCommand ToCommand(this CreateGroupRequest request)
    {
        return new(request.Name, request.BranchId, request.CategoryCode);
    }

    public static EnrollmentPlanningInputsResponse ToResponse(this EnrollmentPlanningInputsDto dto)
    {
        return new(dto.EnrollmentId, dto.MissingItems);
    }

    public static GroupResponse ToResponse(this GroupDto dto)
    {
        return new(
            dto.GroupId,
            dto.SchoolId,
            dto.BranchId,
            dto.Name,
            dto.CategoryCode,
            dto.StartedAt,
            dto.EndedAt,
            dto.Revision,
            dto.MembershipVersion
        );
    }

    public static MembershipResponse ToResponse(this MembershipDto dto)
    {
        return new(dto.MembershipId, dto.UserId, dto.Role, dto.StartedAt, dto.EndedAt, dto.Revision);
    }

    public static PlanningInputsResponse ToResponse(this PlanningInputsDto dto)
    {
        return new(dto.SchoolId, dto.Complete, dto.MissingItems)
        {
            Enrollments = dto.Enrollments.Select(x => x.ToResponse()).ToArray(),
        };
    }

    public static RenameSchoolCommand ToCommand(this RenameRequest request)
    {
        return new(request.ExpectedRevision, request.Name);
    }

    public static SchoolPersonResponse ToResponse(this SchoolPersonDto dto)
    {
        return new(dto.UserId, dto.FirstName, dto.LastName, dto.Roles, dto.StudentId, dto.TeacherId);
    }

    public static SchoolResponse ToResponse(this SchoolDto dto)
    {
        return new(dto.SchoolId, dto.Name, dto.Status, dto.Revision);
    }

    public static TeacherResourceResponse ToResponse(this TeacherResourceDto dto)
    {
        return new(dto.TeacherId, dto.UserId);
    }
}
