namespace Vairas.SchoolManagement.Controllers.Notifications.Responses;

/// <summary>
/// Current authorized global UserIds and School display text; not an email authority. TeacherUserIds are those of
/// UserIds who are addressed as the instructor (AC-027: wording per audience).
/// </summary>
public sealed record NotificationRecipientsResponse(
    Guid SchoolId,
    string SchoolName,
    long SchoolRevision,
    Guid[] UserIds,
    DateTimeOffset ValidUntil,
    Guid[]? TeacherUserIds = null
);
