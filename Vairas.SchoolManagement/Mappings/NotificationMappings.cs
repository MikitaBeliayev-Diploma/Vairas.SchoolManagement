namespace Vairas.SchoolManagement.Mappings;

/// <summary>Between the HTTP contract and the business layer.</summary>
public static class NotificationMappings
{
    public static ResolveNotificationRecipientsCommand ToCommand(this NotificationRecipientsRequest request)
    {
        return new(request.SchoolId, request.EnrollmentIds, request.TeacherId, request.Kind);
    }

    public static NotificationRecipientsResponse ToResponse(this NotificationRecipientsDto dto)
    {
        return new(dto.SchoolId, dto.SchoolName, dto.SchoolRevision, dto.UserIds, dto.ValidUntil, dto.TeacherUserIds);
    }
}
