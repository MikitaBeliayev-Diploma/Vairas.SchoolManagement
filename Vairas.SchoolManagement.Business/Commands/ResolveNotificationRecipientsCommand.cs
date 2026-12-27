namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Only a trusted source consumer may request current relationships for source-owned enrollment identifiers.</summary>
public sealed record ResolveNotificationRecipientsCommand(
    Guid SchoolId,
    Guid[] EnrollmentIds,
    Guid? TeacherId,
    string Kind
);
