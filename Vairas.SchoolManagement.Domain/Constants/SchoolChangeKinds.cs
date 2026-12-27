namespace Vairas.SchoolManagement.Domain.Constants;

/// <summary>
/// The kinds of a coordinated school change. The name is stored in the saved command of the change and is part of
/// its fingerprint, so a value never changes.
/// </summary>
public static class SchoolChangeKinds
{
    public const string CreateEnrollment = "CreateEnrollment";
    public const string AcceptInvitation = "AcceptInvitation";
    public const string EndEnrollment = "EndEnrollment";
    public const string EndMembership = "EndMembership";
    public const string AssignGroup = "AssignGroup";
    public const string RemoveGroup = "RemoveGroup";
    public const string AssignTeacher = "AssignTeacher";
    public const string SchoolStatus = "SchoolStatus";
    public const string BranchStatus = "BranchStatus";
    public const string GrantPermission = "GrantPermission";
    public const string RevokePermission = "RevokePermission";
}
