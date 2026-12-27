namespace Vairas.SchoolManagement.Constants;

/// <summary>Names of the authorization policies. A policy of an internal route has the name of the scope it requires.</summary>
public static class AuthorizationPolicies
{
    /// <summary>A person signed in to Vairas; what they may do in a school is decided by the service for each operation.</summary>
    public const string SchoolEntry = "SchoolEntry";

    public const string ProfileProvisioning = "school.profile-provisioning";
    public const string EligibilityRead = "school.eligibility.read";
    public const string ParticipantsRead = "school.participants.read";
    public const string VehicleAuthorityRead = "school.vehicle-authority.read";
    public const string SchedulingRead = "school.scheduling.read";
    public const string CoordinationRead = "school.coordination.read";
    public const string LearningRead = "school.learning.read";
    public const string NotificationsRead = "school.notifications.read";
    public const string DocumentsRead = "school.documents.read";
    public const string AssistantRead = "school.assistant.read";

    /// <summary>The scopes a workload may be granted; each is a policy of its own.</summary>
    public static readonly IReadOnlyList<string> WorkloadScopes =
    [
        ProfileProvisioning,
        EligibilityRead,
        ParticipantsRead,
        VehicleAuthorityRead,
        SchedulingRead,
        CoordinationRead,
        LearningRead,
        NotificationsRead,
        DocumentsRead,
        AssistantRead,
    ];
}
