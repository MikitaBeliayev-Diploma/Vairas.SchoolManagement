namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The training groups with their learners, their teachers and the recorded revisions of their rosters.</summary>
public interface ITrainingGroupRepository
{
    Task<TrainingGroup?> FindAsync(Guid groupId, CancellationToken ct);

    /// <summary>The group, unless it has ended.</summary>
    Task<TrainingGroup?> FindOpenAsync(Guid groupId, CancellationToken ct);

    Task<IReadOnlyList<TrainingGroup>> ListAsync(CancellationToken ct);

    Task<IReadOnlyList<TrainingGroup>> ListCurrentAsync(DateTimeOffset now, CancellationToken ct);

    /// <summary>Every group the enrollment was ever in.</summary>
    Task<IReadOnlyList<StudentGroupMembership>> ListAssociationsOfEnrollmentAsync(
        Guid enrollmentId,
        CancellationToken ct
    );

    Task<IReadOnlyList<StudentGroupMembership>> ListOpenAssociationsOfEnrollmentAsync(
        Guid enrollmentId,
        CancellationToken ct
    );

    Task<IReadOnlyList<StudentGroupMembership>> ListAssociationsOfEnrollmentsAsync(
        IReadOnlyCollection<Guid> enrollmentIds,
        CancellationToken ct
    );

    Task<IReadOnlyList<StudentGroupMembership>> ListAssociationsOfGroupAsync(Guid groupId, CancellationToken ct);

    Task<IReadOnlyList<StudentGroupMembership>> ListAssociationsOfGroupAndEnrollmentsAsync(
        Guid groupId,
        IReadOnlyCollection<Guid> enrollmentIds,
        CancellationToken ct
    );

    Task<IReadOnlyList<StudentGroupMembership>> ListOpenAssociationsAsync(
        Guid groupId,
        Guid enrollmentId,
        CancellationToken ct
    );

    Task<IReadOnlyList<StudentGroupMembership>> ListCurrentAssociationsAsync(DateTimeOffset now, CancellationToken ct);

    Task<IReadOnlyList<TeacherGroupAssignment>> ListTeacherAssignmentsAsync(CancellationToken ct);

    Task<IReadOnlyList<TeacherGroupAssignment>> ListAssignmentsOfGroupAsync(Guid groupId, CancellationToken ct);

    Task<IReadOnlyList<TeacherGroupAssignment>> ListOpenAssignmentsOfGroupAsync(Guid groupId, CancellationToken ct);

    Task<IReadOnlyList<TeacherGroupAssignment>> ListAssignmentsOfTeacherAsync(Guid teacherId, CancellationToken ct);

    Task<IReadOnlyList<TeacherGroupAssignment>> ListOpenAssignmentsOfTeacherAsync(Guid teacherId, CancellationToken ct);

    Task<IReadOnlyList<TeacherGroupAssignment>> ListAssignmentsOfTeacherInGroupAsync(
        Guid groupId,
        Guid teacherId,
        CancellationToken ct
    );

    Task<IReadOnlyList<TeacherGroupAssignment>> ListAssignmentsOfTeacherInGroupsAsync(
        Guid teacherId,
        IReadOnlyCollection<Guid> groupIds,
        CancellationToken ct
    );

    Task<GroupRosterRevision?> FindRosterRevisionAsync(Guid groupId, long membershipRevision, CancellationToken ct);

    /// <summary>The learners of the group as they were recorded with that revision of its roster.</summary>
    Task<IReadOnlyList<GroupRosterMember>> ListRosterMembersAsync(
        Guid groupId,
        long membershipRevision,
        CancellationToken ct
    );

    void Add(TrainingGroup group);

    void Add(StudentGroupMembership association);

    void Add(TeacherGroupAssignment assignment);

    void Add(GroupRosterRevision revision);

    void Add(GroupRosterMember member);
}
