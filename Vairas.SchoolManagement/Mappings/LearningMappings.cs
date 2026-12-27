namespace Vairas.SchoolManagement.Mappings;

/// <summary>Between the HTTP contract and the business layer.</summary>
public static class LearningMappings
{
    public static CheckLearningAuthorityCommand ToCommand(this LearningAuthorityRequest request)
    {
        return new(
            request.SchoolId,
            request.ActorUserId,
            request.EnrollmentId,
            request.TeacherId,
            request.GroupId,
            request.EvidenceRevalidation,
            request.LessonInstructor
        );
    }

    public static LearningAuthorityResponse ToResponse(this LearningAuthorityDto dto)
    {
        return new(
            dto.SchoolId,
            dto.ActorUserId,
            dto.EnrollmentId,
            dto.StudentId,
            dto.Category,
            dto.EnrollmentStatus,
            dto.SchoolRevision,
            dto.EnrollmentRevision,
            dto.Allowed,
            dto.Administrator,
            dto.Teacher,
            dto.Assessor,
            dto.Self,
            dto.AssignedTeacher,
            dto.GroupId,
            dto.ProgramVersionId,
            dto.BranchId,
            dto.ValidUntil,
            dto.AuthorityBasis,
            dto.RevisionEffectiveAt,
            dto.RevisionEffectScope
        );
    }

    public static LearningParticipant ToResponse(this LearningParticipantDto dto)
    {
        return new(dto.EnrollmentId, dto.StudentId);
    }

    public static ListPlanningResourcesCommand ToCommand(this LearningPlanningResourcesRequest request)
    {
        return new(request.SchoolId, request.ActorUserId, request.EnrollmentId, request.GroupId, request.TeacherId);
    }

    public static LearningPlanningResourcesResponse ToResponse(this LearningPlanningResourcesDto dto)
    {
        return new(
            dto.SchoolId,
            dto.Category,
            dto.BranchId,
            dto.TeacherIds,
            dto.Participants.Select(x => x.ToResponse()).ToArray(),
            dto.ValidUntil
        );
    }
}
