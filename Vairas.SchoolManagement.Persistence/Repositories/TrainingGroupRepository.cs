namespace Vairas.SchoolManagement.Persistence.Repositories;

public sealed class TrainingGroupRepository(SchoolDbContext db) : ITrainingGroupRepository
{
    public Task<TrainingGroup?> FindAsync(Guid groupId, CancellationToken ct)
    {
        return db.OfSchool<TrainingGroup>().SingleOrDefaultAsync(x => x.GroupId == groupId, ct);
    }

    public Task<TrainingGroup?> FindOpenAsync(Guid groupId, CancellationToken ct)
    {
        return db.OfSchool<TrainingGroup>().SingleOrDefaultAsync(x => x.GroupId == groupId && x.EndedAt == null, ct);
    }

    public async Task<IReadOnlyList<TrainingGroup>> ListAsync(CancellationToken ct)
    {
        return await db.OfSchool<TrainingGroup>().ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<TrainingGroup>> ListCurrentAsync(DateTimeOffset now, CancellationToken ct)
    {
        return await db.OfSchool<TrainingGroup>()
            .Where(x => x.StartedAt <= now && (x.EndedAt == null || x.EndedAt > now))
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StudentGroupMembership>> ListAssociationsOfEnrollmentAsync(
        Guid enrollmentId,
        CancellationToken ct
    )
    {
        return await db.OfSchool<StudentGroupMembership>().Where(x => x.EnrollmentId == enrollmentId).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StudentGroupMembership>> ListOpenAssociationsOfEnrollmentAsync(
        Guid enrollmentId,
        CancellationToken ct
    )
    {
        return await db.OfSchool<StudentGroupMembership>()
            .Where(x => x.EnrollmentId == enrollmentId && x.LeftAt == null)
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StudentGroupMembership>> ListAssociationsOfEnrollmentsAsync(
        IReadOnlyCollection<Guid> enrollmentIds,
        CancellationToken ct
    )
    {
        return await db.OfSchool<StudentGroupMembership>()
            .Where(x => enrollmentIds.Contains(x.EnrollmentId))
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StudentGroupMembership>> ListAssociationsOfGroupAsync(
        Guid groupId,
        CancellationToken ct
    )
    {
        return await db.OfSchool<StudentGroupMembership>().Where(x => x.GroupId == groupId).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StudentGroupMembership>> ListAssociationsOfGroupAndEnrollmentsAsync(
        Guid groupId,
        IReadOnlyCollection<Guid> enrollmentIds,
        CancellationToken ct
    )
    {
        return await db.OfSchool<StudentGroupMembership>()
            .Where(x => x.GroupId == groupId && enrollmentIds.Contains(x.EnrollmentId))
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StudentGroupMembership>> ListOpenAssociationsAsync(
        Guid groupId,
        Guid enrollmentId,
        CancellationToken ct
    )
    {
        return await db.OfSchool<StudentGroupMembership>()
            .Where(x => x.GroupId == groupId && x.EnrollmentId == enrollmentId && x.LeftAt == null)
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StudentGroupMembership>> ListCurrentAssociationsAsync(
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        return await db.OfSchool<StudentGroupMembership>()
            .Where(x => x.JoinedAt <= now && (x.LeftAt == null || x.LeftAt > now))
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<TeacherGroupAssignment>> ListTeacherAssignmentsAsync(CancellationToken ct)
    {
        return await db.OfSchool<TeacherGroupAssignment>().ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<TeacherGroupAssignment>> ListAssignmentsOfGroupAsync(
        Guid groupId,
        CancellationToken ct
    )
    {
        return await db.OfSchool<TeacherGroupAssignment>().Where(x => x.GroupId == groupId).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<TeacherGroupAssignment>> ListOpenAssignmentsOfGroupAsync(
        Guid groupId,
        CancellationToken ct
    )
    {
        return await db.OfSchool<TeacherGroupAssignment>()
            .Where(x => x.GroupId == groupId && x.EndedAt == null)
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<TeacherGroupAssignment>> ListAssignmentsOfTeacherAsync(
        Guid teacherId,
        CancellationToken ct
    )
    {
        return await db.OfSchool<TeacherGroupAssignment>().Where(x => x.TeacherId == teacherId).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<TeacherGroupAssignment>> ListOpenAssignmentsOfTeacherAsync(
        Guid teacherId,
        CancellationToken ct
    )
    {
        return await db.OfSchool<TeacherGroupAssignment>()
            .Where(x => x.TeacherId == teacherId && x.EndedAt == null)
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<TeacherGroupAssignment>> ListAssignmentsOfTeacherInGroupAsync(
        Guid groupId,
        Guid teacherId,
        CancellationToken ct
    )
    {
        return await db.OfSchool<TeacherGroupAssignment>()
            .Where(x => x.GroupId == groupId && x.TeacherId == teacherId)
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<TeacherGroupAssignment>> ListAssignmentsOfTeacherInGroupsAsync(
        Guid teacherId,
        IReadOnlyCollection<Guid> groupIds,
        CancellationToken ct
    )
    {
        return await db.OfSchool<TeacherGroupAssignment>()
            .Where(x => x.TeacherId == teacherId && groupIds.Contains(x.GroupId))
            .ToArrayAsync(ct);
    }

    public Task<GroupRosterRevision?> FindRosterRevisionAsync(
        Guid groupId,
        long membershipRevision,
        CancellationToken ct
    )
    {
        return db.OfSchool<GroupRosterRevision>()
            .SingleOrDefaultAsync(x => x.GroupId == groupId && x.MembershipRevision == membershipRevision, ct);
    }

    public async Task<IReadOnlyList<GroupRosterMember>> ListRosterMembersAsync(
        Guid groupId,
        long membershipRevision,
        CancellationToken ct
    )
    {
        return await db.OfSchool<GroupRosterMember>()
            .Where(x => x.GroupId == groupId && x.MembershipRevision == membershipRevision)
            .ToArrayAsync(ct);
    }

    public void Add(TrainingGroup group)
    {
        db.TrainingGroups.Add(group);
    }

    public void Add(StudentGroupMembership association)
    {
        db.StudentGroupMemberships.Add(association);
    }

    public void Add(TeacherGroupAssignment assignment)
    {
        db.TeacherGroupAssignments.Add(assignment);
    }

    public void Add(GroupRosterRevision revision)
    {
        db.GroupRosterRevisions.Add(revision);
    }

    public void Add(GroupRosterMember member)
    {
        db.GroupRosterMembers.Add(member);
    }
}
