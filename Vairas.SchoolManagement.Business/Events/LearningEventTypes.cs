namespace Vairas.SchoolManagement.Business.Events;

/// <summary>The types of the events the service publishes; the names are those of the AsyncAPI document.</summary>
public static class LearningEventTypes
{
    public const string StudentEnrollmentStarted = "StudentEnrollmentStarted";
    public const string StudentEnrollmentCompleted = "StudentEnrollmentCompleted";
    public const string StudentEnrollmentEnded = "StudentEnrollmentEnded";
    public const string StudentAssignedToGroup = "StudentAssignedToGroup";
    public const string StudentRemovedFromGroup = "StudentRemovedFromGroup";
    public const string TeacherAssignedToGroup = "TeacherAssignedToGroup";
    public const string SchoolMembershipEnded = "SchoolMembershipEnded";
    public const string SchoolLearningAuthorityChanged = "SchoolLearningAuthorityChanged";
}
