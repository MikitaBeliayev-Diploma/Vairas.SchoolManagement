using Vairas.SchoolManagement.Domain;

namespace Vairas.SchoolManagement.Business;

/// <summary>Current authorized global UserIds and School display text; not an email authority.</summary>
/// <param name="TeacherUserIds">Those of <paramref name="UserIds"/> who are addressed as the instructor (AC-027: wording per audience).</param>
public sealed record NotificationRecipientsResponse(
    Guid SchoolId,
    string SchoolName,
    long SchoolRevision,
    Guid[] UserIds,
    DateTimeOffset ValidUntil,
    Guid[]? TeacherUserIds = null
);
