namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchedulingAuthorityService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IMembershipReviewRepository membershipReviewRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    IOperationRepository operationRepository,
    IUserActivity activity,
    SchoolAccessOptions access,
    TimeProvider clock
) : ISchedulingAuthorityService
{
    private static bool InEffect(MembershipPermissionGrant x, DateTimeOffset now) =>
        x.StartedAt <= now && (x.EndedAt is null || x.EndedAt > now);

    private async Task<(School Row, SchoolMembership[] Roles, bool Admin)> ReadScopeAsync(
        Guid school,
        Guid actor,
        CancellationToken ct
    )
    {
        var now = await unitOfWork.NowAsync(ct);
        var row = await schoolRepository.FindActiveAsync(school, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if ((await operationRepository.ListPendingCoordinationAsync(ct)).Count > 0)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        var roles = (await membershipRepository.ListOfUserAsync(actor, ct))
            .Where(x => SchoolRules.Effective(x, now))
            .ToArray();
        if (roles.Length == 0 && !access.IsPlatformOperator(actor))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        return (row, roles, roles.Any(x => x.Role == SchoolRole.Administrator));
    }

    public async Task<SchedulingSnapshotDto> AccessAsync(Guid school, Guid actor, CancellationToken ct)
    {
        SchoolRules.Id(school);
        SchoolRules.Id(actor);
        var started = clock.GetUtcNow();
        await activity.RequireActiveAsync(actor, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var (row, roles, admin) = await ReadScopeAsync(school, actor, ct);
        var now = await unitOfWork.NowAsync(ct);
        var ids = roles.Select(x => x.MembershipId).ToArray();
        var grants = await membershipRepository.ListGrantsAsync(ids, ct);
        return new(
            school,
            row.Revision,
            actor,
            Guid.Empty,
            Guid.Empty,
            true,
            admin,
            admin && grants.Any(x => x.Permission == Permission.SchoolRuleOwner && InEffect(x, now)),
            admin && access.LessonCorrectionUserIds.Contains(actor),
            false,
            roles.Any(x => x.Role == SchoolRole.Teacher),
            null,
            null,
            null,
            null,
            "",
            [],
            default,
            default,
            started.AddSeconds(30)
        );
    }

    /// <summary>
    /// What Scheduling needs to know to place a lesson: that the teacher, the branch and the learners belong to this
    /// school for the whole of the lesson, and what the actor may do. An individual lesson names an enrollment; a
    /// group lesson names a group, whose roster becomes the participants.
    /// </summary>
    public async Task<SchedulingSnapshotDto> SnapshotAsync(BuildSchedulingSnapshotCommand value, CancellationToken ct)
    {
        var lesson = value.Request;
        SchoolRules.Id(lesson.SchoolId);
        SchoolRules.Id(value.ActorUserId);
        SchoolRules.Id(lesson.TeacherId);
        SchoolRules.Id(lesson.BranchId);
        SchoolRules.Interval(lesson.StartsAt, lesson.EndsAt);
        var started = clock.GetUtcNow();
        await activity.RequireActiveAsync(value.ActorUserId, ct);
        var teacher = await activity.BindingAsync(ProfileKinds.Teacher, lesson.TeacherId, ct);
        if (!teacher.Active)
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        ProfileBinding? student = lesson.StudentId is Guid studentId
            ? await activity.BindingAsync(ProfileKinds.Student, studentId, ct)
            : null;
        await using var transaction = await unitOfWork.BeginTransactionAsync(lesson.SchoolId, false, ct);
        var (school, roles, admin) = await ReadScopeAsync(lesson.SchoolId, value.ActorUserId, ct);
        var now = await unitOfWork.NowAsync(ct);
        // AC-087: a learner profile that is bound to no active account has no established identity. The administrator is told
        // so; anyone else is simply denied.
        if (student is not null && !student.Active)
        {
            throw admin
                ? new ConflictException(FailureReasons.IdentityUnresolved)
                : new ForbiddenException(FailureReasons.AccessDenied);
        }

        var branch = await schoolRepository.FindActiveBranchAsync(lesson.BranchId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        var teacherRoles = await membershipRepository.ListOfUserInRoleAsync(teacher.UserId, SchoolRole.Teacher, ct);
        if (
            !teacherRoles.Any(x =>
                SchoolRules.Effective(x, now)
                && SchoolRules.Covers(x.StartedAt, x.EndedAt, lesson.StartsAt, lesson.EndsAt)
            )
        )
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var participants = Array.Empty<SchedulingParticipantDto>();
        long? rosterRevision = null;
        if (lesson.EnrollmentId is Guid enrollmentId)
        {
            await RequireLearnerOfLessonAsync(value, enrollmentId, student, teacher, roles, admin, ct);
        }
        else if (lesson.GroupId is Guid groupId)
        {
            var group = await GroupOfLessonAsync(lesson, groupId, branch, ct);
            participants = await RosterOfLessonAsync(lesson, group, ct);
            await RequireParticipantsAsync(value, participants, teacher, roles, admin, ct);
            rosterRevision = group.MembershipRevision;
        }
        else
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        var teacherAssessor = await IsAssessorAsync(teacherRoles, lesson, now, ct);
        var grants = await membershipRepository.ListGrantsAsync(roles.Select(x => x.MembershipId).ToArray(), ct);
        return new(
            lesson.SchoolId,
            school.Revision,
            value.ActorUserId,
            lesson.TeacherId,
            lesson.BranchId,
            true,
            admin,
            admin && grants.Any(x => x.Permission == Permission.SchoolRuleOwner && InEffect(x, now)),
            admin && access.LessonCorrectionUserIds.Contains(value.ActorUserId),
            teacherAssessor,
            roles.Any(x => x.Role == SchoolRole.Teacher),
            lesson.EnrollmentId,
            lesson.StudentId,
            lesson.GroupId,
            rosterRevision,
            lesson.Category,
            participants,
            lesson.StartsAt,
            lesson.EndsAt,
            started.AddSeconds(30)
        );
    }

    /// <summary>
    /// The enrollment is the named learner's, active in the category of the lesson for the whole of it. Besides the
    /// administrator only that learner and that teacher learn anything about the lesson.
    /// </summary>
    private async Task RequireLearnerOfLessonAsync(
        BuildSchedulingSnapshotCommand value,
        Guid enrollmentId,
        ProfileBinding? student,
        ProfileBinding teacher,
        SchoolMembership[] roles,
        bool admin,
        CancellationToken ct
    )
    {
        var lesson = value.Request;
        var enrollment = await enrollmentRepository.FindAsync(enrollmentId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (
            student is null
            || enrollment.StudentId != lesson.StudentId
            || enrollment.CategoryCode != lesson.Category
            || enrollment.Status != EnrollmentStatus.Active
            || !SchoolRules.Covers(enrollment.StartedAt, enrollment.EndedAt, lesson.StartsAt, lesson.EndsAt)
        )
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var studentRoles = await membershipRepository.ListOfUserInRoleAsync(student.UserId, SchoolRole.Student, ct);
        if (!studentRoles.Any(x => SchoolRules.Covers(x.StartedAt, x.EndedAt, lesson.StartsAt, lesson.EndsAt)))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        if (
            !admin
            && !(value.ActorUserId == student.UserId && roles.Any(x => x.Role == SchoolRole.Student))
            && !(value.ActorUserId == teacher.UserId && roles.Any(x => x.Role == SchoolRole.Teacher))
        )
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        if (value.Allocating)
        {
            await IdentityHolds.RequireNoneAsync(membershipReviewRepository, [enrollmentId], admin, ct);
        }
    }

    /// <summary>The group is of the branch and the category of the lesson, and the teacher is assigned to it throughout.</summary>
    private async Task<TrainingGroup> GroupOfLessonAsync(
        LessonPlacement lesson,
        Guid groupId,
        Branch branch,
        CancellationToken ct
    )
    {
        var group = await trainingGroupRepository.FindAsync(groupId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (
            group.BranchId != branch.BranchId
            || group.CategoryCode != lesson.Category
            || !SchoolRules.Covers(group.StartedAt, group.EndedAt, lesson.StartsAt, lesson.EndsAt)
        )
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var assignments = await trainingGroupRepository.ListAssignmentsOfTeacherInGroupAsync(
            groupId,
            lesson.TeacherId,
            ct
        );
        if (!assignments.Any(x => SchoolRules.Covers(x.AssignedAt, x.EndedAt, lesson.StartsAt, lesson.EndsAt)))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        return group;
    }

    /// <summary>The learners of the current roster who are in the group, and enrolled, for the whole of the lesson.</summary>
    private async Task<SchedulingParticipantDto[]> RosterOfLessonAsync(
        LessonPlacement lesson,
        TrainingGroup group,
        CancellationToken ct
    )
    {
        var roster = await trainingGroupRepository.ListRosterMembersAsync(group.GroupId, group.MembershipRevision, ct);
        var participants = roster
            .Where(x =>
                SchoolRules.Covers(x.JoinedAt, x.LeftAt, lesson.StartsAt, lesson.EndsAt)
                && SchoolRules.Covers(x.EnrollmentStartedAt, x.EnrollmentEndedAt, lesson.StartsAt, lesson.EndsAt)
            )
            .Select(x => new SchedulingParticipantDto(x.EnrollmentId, x.StudentId))
            .ToArray();
        if (participants.Length == 0 || participants.Select(x => x.StudentId).Distinct().Count() != participants.Length)
        {
            throw new ConflictException(FailureReasons.AmbiguousParticipant);
        }

        return participants;
    }

    /// <summary>
    /// Every participant is an active user and a learner of the school for the whole of the lesson. Besides the
    /// administrator only the teacher and the participants learn anything about the lesson.
    /// </summary>
    private async Task RequireParticipantsAsync(
        BuildSchedulingSnapshotCommand value,
        SchedulingParticipantDto[] participants,
        ProfileBinding teacher,
        SchoolMembership[] roles,
        bool admin,
        CancellationToken ct
    )
    {
        var lesson = value.Request;
        var isParticipant = false;
        foreach (var participant in participants)
        {
            var binding = await activity.BindingAsync(ProfileKinds.Student, participant.StudentId, ct);
            if (!binding.Active)
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            await activity.RequireActiveAsync(binding.UserId, ct);
            var studentRoles = await membershipRepository.ListOfUserInRoleAsync(binding.UserId, SchoolRole.Student, ct);
            if (!studentRoles.Any(x => SchoolRules.Covers(x.StartedAt, x.EndedAt, lesson.StartsAt, lesson.EndsAt)))
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            if (binding.UserId == value.ActorUserId && roles.Any(x => x.Role == SchoolRole.Student))
            {
                isParticipant = true;
            }
        }

        if (!admin && value.ActorUserId != teacher.UserId && !isParticipant)
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        if (value.Allocating)
        {
            await IdentityHolds.RequireNoneAsync(
                membershipReviewRepository,
                participants.Select(x => x.EnrollmentId).ToArray(),
                admin,
                ct
            );
        }
    }

    /// <summary>Whether the teacher holds the assessor permission now and for the whole of the lesson.</summary>
    private async Task<bool> IsAssessorAsync(
        IReadOnlyList<SchoolMembership> teacherRoles,
        LessonPlacement lesson,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var membershipIds = teacherRoles
            .Where(x => SchoolRules.Effective(x, now))
            .Select(x => x.MembershipId)
            .ToArray();
        var grants = await membershipRepository.ListGrantsOfPermissionAsync(membershipIds, Permission.Assessor, ct);
        return grants.Any(x =>
            InEffect(x, now) && SchoolRules.Covers(x.StartedAt, x.EndedAt, lesson.StartsAt, lesson.EndsAt)
        );
    }
}
