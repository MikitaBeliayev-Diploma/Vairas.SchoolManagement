namespace Vairas.SchoolManagement.Mappings;

/// <summary>Between the HTTP contract and the business layer.</summary>
public static class DocumentMappings
{
    public static CheckDocumentAuthorityCommand ToCommand(this DocumentAuthorityRequest request)
    {
        return new(request.SchoolId, request.ActorUserId, request.EnrollmentId, request.TeacherId);
    }

    public static DocumentAuthorityResponse ToResponse(this DocumentAuthorityDto dto)
    {
        return new(
            dto.SchoolId,
            dto.ActorUserId,
            dto.EnrollmentId,
            dto.StudentId,
            dto.SchoolName,
            dto.Category,
            dto.EnrollmentStatus,
            dto.SchoolRevision,
            dto.EnrollmentRevision,
            dto.Administrator,
            dto.Self,
            dto.AssignedTeacher,
            dto.ValidUntil
        );
    }
}
