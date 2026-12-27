namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchedulingEligibilityService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    ISchoolAdmission admission,
    IUserActivity activity,
    TimeProvider clock
) : ISchedulingEligibilityService
{
    public async Task<ParticipantsResponse> ParticipantsAsync(
        Guid school,
        Guid group,
        long? revision,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct
    )
    {
        SchoolRules.Id(school);
        SchoolRules.Id(group);
        SchoolRules.Interval(from, to);
        if (revision.HasValue)
        {
            SchoolRules.Revision(revision);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var g = await trainingGroupRepository.FindAsync(group, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (!SchoolRules.Covers(g.StartedAt, g.EndedAt, from, to))
        {
            throw new ConflictException(FailureReasons.GroupIntervalInvalid);
        }

        var selected = revision ?? g.MembershipRevision;
        if (!revision.HasValue)
        {
            if (await schoolRepository.FindActiveAsync(school, ct) is null)
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            if (await admission.HasPendingCoordinationAsync(ct))
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }
        }
        if (await trainingGroupRepository.FindRosterRevisionAsync(group, selected, ct) is null)
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        var members = await trainingGroupRepository.ListRosterMembersAsync(group, selected, ct);
        var eligible = members
            .Where(x =>
                SchoolRules.Covers(x.JoinedAt, x.LeftAt, from, to)
                && SchoolRules.Covers(x.EnrollmentStartedAt, x.EnrollmentEndedAt, from, to)
            )
            .ToArray();
        if (eligible.GroupBy(x => x.StudentId).Any(x => x.Count() > 1))
        {
            throw new ConflictException(FailureReasons.AmbiguousParticipant);
        }

        return new(
            group,
            school,
            selected,
            eligible
                .Select(x => new ParticipantResponse(x.EnrollmentId, x.StudentId))
                .OrderBy(x => x.EnrollmentId)
                .ToArray()
        );
    }

    /// <summary>
    /// Whether the learner of an enrollment can be given a lesson by a teacher. The owner of users is asked between
    /// two reads, so no transaction is open during those calls, and the second read refuses an enrollment that has
    /// changed in between. The whole answer has thirty seconds.
    /// </summary>
    public async Task<EligibilityResponse> EligibilityAsync(
        Guid school,
        Guid enrollment,
        Guid actor,
        Guid teacher,
        CancellationToken ct
    )
    {
        var deadline = clock.GetUtcNow().AddSeconds(30);
        SchoolRules.Id(school);
        SchoolRules.Id(enrollment);
        SchoolRules.Id(actor);
        SchoolRules.Id(teacher);
        var (row, roles) = await ReadEnrollmentAndRolesAsync(school, enrollment, actor, ct);
        var studentBinding = await activity.BindingAsync("Student", row.StudentId, ct);
        var teacherBinding = await activity.BindingAsync("Teacher", teacher, ct);
        if (
            studentBinding.ProfileId != row.StudentId
            || studentBinding.Kind != "Student"
            || teacherBinding.ProfileId != teacher
            || teacherBinding.Kind != "Teacher"
            || !studentBinding.Active
            || !teacherBinding.Active
        )
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        if (!IsParty(roles, actor, studentBinding, teacherBinding))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        await activity.RequireActiveAsync(actor, ct);
        await activity.RequireActiveAsync(studentBinding.UserId, ct);
        await activity.RequireActiveAsync(teacherBinding.UserId, ct);
        // Re-read local eligibility after external calls; no SQL lock spans RPC.
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var now = await unitOfWork.NowAsync(ct);
        var current = await enrollmentRepository.FindAsync(enrollment, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (
            current.Revision != row.Revision
            || await schoolRepository.FindActiveAsync(school, ct) is null
            || await admission.HasPendingCoordinationAsync(ct)
        )
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        var memberships = await membershipRepository.ListAsync(ct);
        if (now >= deadline)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        var currentRoles = memberships.Where(x => x.UserId == actor && SchoolRules.Effective(x, now)).ToArray();
        if (!IsParty(currentRoles, actor, studentBinding, teacherBinding))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        var active =
            current.Status == EnrollmentStatus.Active
            && SchoolRules.Effective(new() { StartedAt = current.StartedAt, EndedAt = current.EndedAt }, now)
            && memberships.Any(x =>
                x.UserId == studentBinding.UserId && x.Role == SchoolRole.Student && SchoolRules.Effective(x, now)
            );
        var teacherAllowed = memberships.Any(x =>
            x.UserId == teacherBinding.UserId && x.Role == SchoolRole.Teacher && SchoolRules.Effective(x, now)
        );
        return new(
            current.EnrollmentId,
            school,
            current.StudentId,
            active,
            current.CategoryCode,
            current.Revision,
            teacherAllowed
        );
    }

    /// <summary>The enrollment and the memberships the actor has now. A school in the middle of a change answers nothing.</summary>
    private async Task<(StudentEnrollment Enrollment, SchoolMembership[] Roles)> ReadEnrollmentAndRolesAsync(
        Guid school,
        Guid enrollment,
        Guid actor,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        if (await schoolRepository.FindActiveAsync(school, ct) is null)
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        var now = await unitOfWork.NowAsync(ct);
        var row = await enrollmentRepository.FindAsync(enrollment, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        var roles = (await membershipRepository.ListOfUserAsync(actor, ct))
            .Where(x => SchoolRules.Effective(x, now))
            .ToArray();
        if (roles.Length == 0 || await admission.HasPendingCoordinationAsync(ct))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        return (row, roles);
    }

    /// <summary>The administrator, the learner of the enrollment or the teacher in question.</summary>
    private static bool IsParty(
        SchoolMembership[] roles,
        Guid actor,
        ProfileBinding studentBinding,
        ProfileBinding teacherBinding
    )
    {
        return roles.Any(x => x.Role == SchoolRole.Administrator)
            || roles.Any(x => x.Role == SchoolRole.Student) && actor == studentBinding.UserId
            || roles.Any(x => x.Role == SchoolRole.Teacher) && actor == teacherBinding.UserId;
    }
}
