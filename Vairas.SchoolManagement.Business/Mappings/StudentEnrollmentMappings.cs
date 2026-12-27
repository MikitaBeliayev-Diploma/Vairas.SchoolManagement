namespace Vairas.SchoolManagement.Business.Mappings;

public static class StudentEnrollmentMappings
{
    public static EnrollmentDto ToDto(this StudentEnrollment enrollment)
    {
        return new(
            enrollment.EnrollmentId,
            enrollment.SchoolId,
            enrollment.StudentId,
            enrollment.CategoryCode,
            enrollment.Status,
            enrollment.Revision,
            enrollment.StartedAt,
            enrollment.EndedAt
        );
    }
}
