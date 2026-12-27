using Vairas.SchoolManagement.Domain;

namespace Vairas.SchoolManagement.Business;

public sealed partial class SchoolService
{
    public async Task<IReadOnlyList<TeacherResourceResponse>> TeachersAsync(
        Guid school,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var session = await Open(school, actor, true, false, ct);
        var now = await session.NowAsync(ct);
        var members = await session.ListAsync<SchoolMembership>(
            x => x.SchoolId == school && x.Role == SchoolRole.Teacher,
            ct
        );
        var result = new List<TeacherResourceResponse>();
        foreach (var member in members.Where(x => SchoolRules.Effective(x, now)))
        {
            var profile = await activity.RoleProfilesAsync(member.UserId, ct);
            if (profile.Status == "Active" && profile.TeacherId is Guid id)
            {
                result.Add(new(id, member.UserId));
            }
        }
        return result;
    }

    public async Task<IReadOnlyList<WorkspaceResponse>> WorkspacesAsync(SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        var result = new List<WorkspaceResponse>();
        foreach (var id in await store.DiscoverAsync(actor.UserId, actor.StudentId, ct))
        {
            await using var s = await store.OpenAsync(id, false, ct);
            var now = await s.NowAsync(ct);
            var memberships = (
                await s.ListAsync<SchoolMembership>(x => x.SchoolId == id && x.UserId == actor.UserId, ct)
            )
                .Where(x => SchoolRules.Effective(x, now))
                .ToArray();
            var row = await s.FindAsync<School>(x => x.SchoolId == id, ct);
            if (row is null || row.Status != SchoolStatus.Active || memberships.Length == 0)
            {
                continue;
            }

            var ids = memberships.Select(x => x.MembershipId).ToArray();
            var grants = await s.ListAsync<MembershipPermissionGrant>(
                x => x.SchoolId == id && ids.Contains(x.MembershipId),
                ct
            );
            result.Add(
                new(
                    id,
                    row.Name,
                    memberships.Select(x => x.Role.ToString()).Distinct().ToArray(),
                    grants
                        .Where(x => x.StartedAt <= now && (x.EndedAt == null || x.EndedAt > now))
                        .Select(x => x.Permission.ToString())
                        .Distinct()
                        .ToArray()
                )
            );
        }
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        return result.OrderBy(x => x.Name).ThenBy(x => x.SchoolId).ToArray();
    }

    public async Task<IReadOnlyList<EnrollmentResponse>> VisibleEnrollmentsAsync(
        Guid school,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        var (result, learners) = await VisibleCoreAsync(school, actor, ct);
        if (learners.Length == 0 || result.Count == 0)
        {
            return result;
        }
        // Names are for the school administrator only and only decorate the list: without User Management the list is
        // returned without them. The school snapshot is closed before User Management is asked.
        IReadOnlyList<PersonName> names;
        try
        {
            names = await activity.NamesAsync(learners, ct);
        }
        catch (VairasBaseException)
        {
            return result;
        }
        var byStudent = names
            .Where(x => x.StudentId.HasValue)
            .GroupBy(x => x.StudentId!.Value)
            .ToDictionary(x => x.Key, x => x.First());
        return result
            .Select(e =>
                byStudent.TryGetValue(e.StudentId, out var n)
                    ? e with
                    {
                        StudentName = n.FirstName + " " + n.LastName,
                    }
                    : e
            )
            .ToArray();
    }

    private async Task<(List<EnrollmentResponse> Result, Guid[] Learners)> VisibleCoreAsync(
        Guid school,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var session = await Open(school, actor, false, false, ct);
        var administrator = await Admin(session, school, actor.UserId, await session.NowAsync(ct), ct) is not null;
        var learners = administrator
            ? (await session.ListAsync<SchoolMembership>(x => x.SchoolId == school && x.Role == SchoolRole.Student, ct))
                .Select(x => x.UserId)
                .Distinct()
                .ToArray()
            : [];
        var rows = await session.ListAsync<StudentEnrollment>(x => x.SchoolId == school, ct);
        var result = new List<EnrollmentResponse>();
        foreach (var row in rows)
        {
            try
            {
                var visible = await EnrollmentAsync(school, row.EnrollmentId, actor, ct);
                var now = await session.NowAsync(ct);
                var assignments = await session.ListAsync<StudentGroupMembership>(
                    x => x.SchoolId == school && x.EnrollmentId == row.EnrollmentId,
                    ct
                );
                var current = assignments
                    .Where(x => x.JoinedAt <= now && (x.LeftAt == null || x.LeftAt > now))
                    .OrderByDescending(x => x.JoinedAt)
                    .FirstOrDefault();
                result.Add(
                    visible with
                    {
                        GroupId = current?.GroupId,
                        ProgramVersionId = current?.AssociationProgramVersionId,
                    }
                );
            }
            catch (NotFoundException) { }
        }
        return (result, learners);
    }
}
