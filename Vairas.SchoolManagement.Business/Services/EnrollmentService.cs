namespace Vairas.SchoolManagement.Business.Services;

public sealed class EnrollmentService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    ISchoolAdmission admission,
    IUserActivity activity,
    SchoolAccessOptions access,
    TimeProvider clock
) : IEnrollmentService
{
    public async Task<IReadOnlyList<EnrollmentResponse>> VisibleEnrollmentsAsync(
        Guid school,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        var (result, learners) = await ListVisibleAsync(school, actor, ct);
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

    private async Task<(List<EnrollmentResponse> Result, Guid[] Learners)> ListVisibleAsync(
        Guid school,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await admission.OpenAsync(school, actor, administrator: false, write: false, ct);
        var administrator =
            await admission.FindAdministratorAsync(actor.UserId, await unitOfWork.NowAsync(ct), ct) is not null;
        var learners = administrator
            ? (await membershipRepository.ListInRoleAsync(SchoolRole.Student, ct))
                .Select(x => x.UserId)
                .Distinct()
                .ToArray()
            : [];
        var rows = await enrollmentRepository.ListAsync(ct);
        var result = new List<EnrollmentResponse>();
        foreach (var row in rows)
        {
            try
            {
                var visible = await VisibleEnrollmentAsync(row.EnrollmentId, actor, ct);
                var now = await unitOfWork.NowAsync(ct);
                var assignments = await trainingGroupRepository.ListAssociationsOfEnrollmentAsync(row.EnrollmentId, ct);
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

    public async Task<EnrollmentResponse> EnrollmentAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Id(id);
        await using var transaction = await admission.OpenAsync(school, actor, administrator: false, write: false, ct);
        return await VisibleEnrollmentAsync(id, actor, ct);
    }

    /// <summary>
    /// The enrollment as the actor may see it: the learner themselves, an administrator, or a teacher of a group the
    /// enrollment is in now. It runs inside the open transaction of the school.
    /// </summary>
    private async Task<EnrollmentResponse> VisibleEnrollmentAsync(Guid id, SchoolActor actor, CancellationToken ct)
    {
        var row = await enrollmentRepository.FindAsync(id, ct) ?? throw new NotFoundException(FailureReasons.NotFound);
        if (
            !access.IsPlatformOperator(actor.UserId)
            && actor.StudentId != row.StudentId
            && await admission.FindAdministratorAsync(actor.UserId, await unitOfWork.NowAsync(ct), ct) is null
        )
        {
            if (actor.TeacherId is not Guid teacher)
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            var now = await unitOfWork.NowAsync(ct);
            var memberships = await membershipRepository.ListOfUserInRoleAsync(actor.UserId, SchoolRole.Teacher, ct);
            var groups = (await trainingGroupRepository.ListAssociationsOfEnrollmentAsync(id, ct))
                .Where(x => x.JoinedAt <= now && (x.LeftAt == null || x.LeftAt > now))
                .Select(x => x.GroupId)
                .ToArray();
            if (
                !memberships.Any(x => SchoolRules.Effective(x, now))
                || !(await trainingGroupRepository.ListAssignmentsOfTeacherInGroupsAsync(teacher, groups, ct)).Any(x =>
                    x.AssignedAt <= now && (x.EndedAt == null || x.EndedAt > now)
                )
            )
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }
        }
        return SchoolRules.Enrollment(row);
    }

    public async Task<IReadOnlyList<EnrollmentResponse>> MyEnrollmentsAsync(SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        if (actor.StudentId is not Guid student)
        {
            return [];
        }

        var result = new List<EnrollmentResponse>();
        foreach (var school in await schoolRepository.ListIdsOfUserAsync(actor.UserId, student, ct))
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
            result.AddRange(
                (await enrollmentRepository.ListOfStudentAsync(student, ct)).Select(SchoolRules.Enrollment)
            );
        }
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        return result.OrderBy(x => x.SchoolId).ThenBy(x => x.EnrollmentId).ToArray();
    }
}
