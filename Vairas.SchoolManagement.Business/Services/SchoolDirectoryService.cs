namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchoolDirectoryService(
    IUnitOfWork unitOfWork,
    IMembershipRepository membershipRepository,
    ISchoolAdmission admission,
    IUserActivity activity
) : ISchoolDirectoryService
{
    public async Task<IReadOnlyList<TeacherResourceResponse>> TeachersAsync(
        Guid school,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await admission.OpenAsync(school, actor, administrator: true, write: false, ct);
        var now = await unitOfWork.NowAsync(ct);
        var members = await membershipRepository.ListInRoleAsync(SchoolRole.Teacher, ct);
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

    public async Task<IReadOnlyList<MembershipResponse>> MembershipsAsync(
        Guid school,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await admission.OpenAsync(school, actor, administrator: true, write: false, ct);
        return (await membershipRepository.ListAsync(ct))
            .Select(x => new MembershipResponse(x.MembershipId, x.UserId, x.Role, x.StartedAt, x.EndedAt, x.Revision))
            .ToArray();
    }

    /// <summary>Names of the people of the school for its current administrator only; a platform operator without an
    /// administrator membership is not told names. The membership snapshot closes before User Management is asked.</summary>
    public async Task<IReadOnlyList<SchoolPersonResponse>> PeopleAsync(
        Guid school,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        IReadOnlyList<SchoolMembership> memberships;
        DateTimeOffset now;
        await using (var transaction = await admission.OpenAsync(school, actor, administrator: true, write: false, ct))
        {
            now = await unitOfWork.NowAsync(ct);
            if (await admission.FindAdministratorAsync(actor.UserId, now, ct) is null)
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            memberships = await membershipRepository.ListAsync(ct);
        }
        var users = memberships.Select(x => x.UserId).Distinct().ToArray();
        if (users.Length == 0)
        {
            return [];
        }

        var names = await activity.NamesAsync(users, ct);
        return names
            .Select(n => new SchoolPersonResponse(
                n.UserId,
                n.FirstName,
                n.LastName,
                memberships
                    .Where(m => m.UserId == n.UserId && SchoolRules.Effective(m, now))
                    .Select(m => m.Role.ToString())
                    .Distinct()
                    .Order()
                    .ToArray(),
                n.StudentId,
                n.TeacherId
            ))
            .OrderBy(x => x.LastName, StringComparer.CurrentCulture)
            .ThenBy(x => x.FirstName, StringComparer.CurrentCulture)
            .ThenBy(x => x.UserId)
            .ToArray();
    }
}
