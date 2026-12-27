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

            if (await admission.HasPendingCoordinationAsync(school, ct))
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
        StudentEnrollment row;
        SchoolMembership[] roles;
        await using (var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct))
        {
            if (await schoolRepository.FindActiveAsync(school, ct) is null)
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            var now = await unitOfWork.NowAsync(ct);
            row = await enrollmentRepository.FindAsync(enrollment, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            roles = (await membershipRepository.ListOfUserAsync(actor, ct))
                .Where(x => SchoolRules.Effective(x, now))
                .ToArray();
            if (roles.Length == 0 || await admission.HasPendingCoordinationAsync(school, ct))
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }
        }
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

        var authorized =
            roles.Any(x => x.Role == SchoolRole.Administrator)
            || roles.Any(x => x.Role == SchoolRole.Student) && actor == studentBinding.UserId
            || roles.Any(x => x.Role == SchoolRole.Teacher) && actor == teacherBinding.UserId;
        if (!authorized)
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        await activity.RequireActiveAsync(actor, ct);
        await activity.RequireActiveAsync(studentBinding.UserId, ct);
        await activity.RequireActiveAsync(teacherBinding.UserId, ct);
        // Re-read local eligibility after external calls; no SQL lock spans RPC.
        await using var final = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var time = await unitOfWork.NowAsync(ct);
        var current = await enrollmentRepository.FindAsync(enrollment, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (
            current.Revision != row.Revision
            || await schoolRepository.FindActiveAsync(school, ct) is null
            || await admission.HasPendingCoordinationAsync(school, ct)
        )
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        var all = await membershipRepository.ListAsync(ct);
        if (time >= deadline)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        var currentRoles = all.Where(x => x.UserId == actor && SchoolRules.Effective(x, time)).ToArray();
        if (
            !currentRoles.Any(x => x.Role == SchoolRole.Administrator)
            && !(actor == studentBinding.UserId && currentRoles.Any(x => x.Role == SchoolRole.Student))
            && !(actor == teacherBinding.UserId && currentRoles.Any(x => x.Role == SchoolRole.Teacher))
        )
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        var active =
            current.Status == EnrollmentStatus.Active
            && SchoolRules.Effective(new() { StartedAt = current.StartedAt, EndedAt = current.EndedAt }, time)
            && all.Any(x =>
                x.UserId == studentBinding.UserId && x.Role == SchoolRole.Student && SchoolRules.Effective(x, time)
            );
        var allowed = all.Any(x =>
            x.UserId == teacherBinding.UserId && x.Role == SchoolRole.Teacher && SchoolRules.Effective(x, time)
        );
        return new(
            current.EnrollmentId,
            school,
            current.StudentId,
            active,
            current.CategoryCode,
            current.Revision,
            allowed
        );
    }
}
