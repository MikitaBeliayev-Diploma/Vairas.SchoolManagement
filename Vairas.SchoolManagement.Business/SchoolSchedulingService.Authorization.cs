namespace Vairas.SchoolManagement.Business;

public sealed partial class SchoolSchedulingService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IMembershipReviewRepository membershipReviewRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    IInvitationRepository invitationRepository,
    IOperationRepository operationRepository,
    ILearningOutboxRepository learningOutboxRepository,
    IUserActivity activity,
    SchoolAccessOptions access,
    ISchoolSchedulingClient scheduling,
    TimeProvider clock,
    ILearningCompletionClient? learning = null
) : ISchoolSchedulingService
{
    private bool Operator(Guid user) => access.PlatformOperatorUserIds.Contains(user);

    private static bool Current(SchoolMembership x, DateTimeOffset now) => SchoolRules.Effective(x, now);

    private static bool Grant(MembershipPermissionGrant x, DateTimeOffset now) =>
        x.StartedAt <= now && (x.EndedAt is null || x.EndedAt > now);

    private async Task<(School Row, SchoolMembership[] Roles, bool Admin)> Scope(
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

        var roles = (await membershipRepository.ListOfUserAsync(actor, ct)).Where(x => Current(x, now)).ToArray();
        if (roles.Length == 0 && !Operator(actor))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        return (row, roles, roles.Any(x => x.Role == SchoolRole.Administrator));
    }

    public async Task<SchedulingSnapshot> AccessAsync(Guid school, Guid actor, CancellationToken ct)
    {
        SchoolRules.Id(school);
        SchoolRules.Id(actor);
        var started = clock.GetUtcNow();
        await activity.RequireActiveAsync(actor, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var (row, roles, admin) = await Scope(school, actor, ct);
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
            admin && grants.Any(x => x.Permission == Permission.SchoolRuleOwner && Grant(x, now)),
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

    public async Task<SchedulingSnapshot> SnapshotAsync(SchedulingSnapshotRequest value, CancellationToken ct)
    {
        var r = value.Request;
        SchoolRules.Id(r.SchoolId);
        SchoolRules.Id(value.ActorUserId);
        SchoolRules.Id(r.TeacherId);
        SchoolRules.Id(r.BranchId);
        SchoolRules.Interval(r.StartsAt, r.EndsAt);
        var started = clock.GetUtcNow();
        await activity.RequireActiveAsync(value.ActorUserId, ct);
        var teacher = await activity.BindingAsync("Teacher", r.TeacherId, ct);
        if (!teacher.Active)
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        ProfileBinding? student = r.StudentId is Guid studentId
            ? await activity.BindingAsync("Student", studentId, ct)
            : null;
        await using var transaction = await unitOfWork.BeginTransactionAsync(r.SchoolId, false, ct);
        var (school, roles, admin) = await Scope(r.SchoolId, value.ActorUserId, ct);
        var now = await unitOfWork.NowAsync(ct);
        // AC-087: a learner profile that is bound to no active account has no established identity. The administrator is told
        // so; anyone else is simply denied.
        if (student is not null && !student.Active)
        {
            throw admin
                ? new ConflictException(FailureReasons.IdentityUnresolved)
                : new ForbiddenException(FailureReasons.AccessDenied);
        }

        var branch = await schoolRepository.FindActiveBranchAsync(r.BranchId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        var teacherRoles = await membershipRepository.ListOfUserInRoleAsync(teacher.UserId, SchoolRole.Teacher, ct);
        if (!teacherRoles.Any(x => Current(x, now) && SchoolRules.Covers(x.StartedAt, x.EndedAt, r.StartsAt, r.EndsAt)))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var participants = Array.Empty<SchedulingParticipant>();
        long? membership = null;
        if (r.EnrollmentId is Guid enrollment)
        {
            var e = await enrollmentRepository.FindAsync(enrollment, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            if (
                student is null
                || e.StudentId != r.StudentId
                || e.CategoryCode != r.Category
                || e.Status != EnrollmentStatus.Active
                || !SchoolRules.Covers(e.StartedAt, e.EndedAt, r.StartsAt, r.EndsAt)
            )
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            if (
                !(await membershipRepository.ListOfUserInRoleAsync(student.UserId, SchoolRole.Student, ct)).Any(x =>
                    SchoolRules.Covers(x.StartedAt, x.EndedAt, r.StartsAt, r.EndsAt)
                )
            )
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
                await IdentityHolds.RequireNoneAsync(membershipReviewRepository, r.SchoolId, [enrollment], admin, ct);
            }
        }
        else if (r.GroupId is Guid group)
        {
            var g = await trainingGroupRepository.FindAsync(group, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            if (
                g.BranchId != branch.BranchId
                || g.CategoryCode != r.Category
                || !SchoolRules.Covers(g.StartedAt, g.EndedAt, r.StartsAt, r.EndsAt)
            )
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            var assignments = await trainingGroupRepository.ListAssignmentsOfTeacherInGroupAsync(
                group,
                r.TeacherId,
                ct
            );
            if (!assignments.Any(x => SchoolRules.Covers(x.AssignedAt, x.EndedAt, r.StartsAt, r.EndsAt)))
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            var roster = await trainingGroupRepository.ListRosterMembersAsync(group, g.MembershipRevision, ct);
            participants = roster
                .Where(x =>
                    SchoolRules.Covers(x.JoinedAt, x.LeftAt, r.StartsAt, r.EndsAt)
                    && SchoolRules.Covers(x.EnrollmentStartedAt, x.EnrollmentEndedAt, r.StartsAt, r.EndsAt)
                )
                .Select(x => new SchedulingParticipant(x.EnrollmentId, x.StudentId))
                .ToArray();
            if (
                participants.Length == 0
                || participants.Select(x => x.StudentId).Distinct().Count() != participants.Length
            )
            {
                throw new ConflictException(FailureReasons.AmbiguousParticipant);
            }

            var isParticipant = false;
            foreach (var participant in participants)
            {
                var binding = await activity.BindingAsync("Student", participant.StudentId, ct);
                if (!binding.Active)
                {
                    throw new ForbiddenException(FailureReasons.AccessDenied);
                }

                await activity.RequireActiveAsync(binding.UserId, ct);
                if (
                    !(await membershipRepository.ListOfUserInRoleAsync(binding.UserId, SchoolRole.Student, ct)).Any(x =>
                        SchoolRules.Covers(x.StartedAt, x.EndedAt, r.StartsAt, r.EndsAt)
                    )
                )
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
                    r.SchoolId,
                    participants.Select(x => x.EnrollmentId).ToArray(),
                    admin,
                    ct
                );
            }

            membership = g.MembershipRevision;
        }
        else
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        var teacherMembershipIds = teacherRoles.Where(x => Current(x, now)).Select(x => x.MembershipId).ToArray();
        var assessorGrants = await membershipRepository.ListGrantsOfPermissionAsync(
            teacherMembershipIds,
            Permission.Assessor,
            ct
        );
        var teacherAssessor = assessorGrants.Any(x =>
            Grant(x, now) && SchoolRules.Covers(x.StartedAt, x.EndedAt, r.StartsAt, r.EndsAt)
        );
        var own = roles.Select(x => x.MembershipId).ToArray();
        var grants = await membershipRepository.ListGrantsAsync(own, ct);
        return new(
            r.SchoolId,
            school.Revision,
            value.ActorUserId,
            r.TeacherId,
            r.BranchId,
            true,
            admin,
            admin && grants.Any(x => x.Permission == Permission.SchoolRuleOwner && Grant(x, now)),
            admin && access.LessonCorrectionUserIds.Contains(value.ActorUserId),
            teacherAssessor,
            roles.Any(x => x.Role == SchoolRole.Teacher),
            r.EnrollmentId,
            r.StudentId,
            r.GroupId,
            membership,
            r.Category,
            participants,
            r.StartsAt,
            r.EndsAt,
            started.AddSeconds(30)
        );
    }

    /// <summary>
    /// AC-010: a draft may name only enrollments, groups and teachers of its own school. The answer does not say which
    /// reference failed, so a foreign identifier is indistinguishable from an unknown one.
    /// </summary>
    public async Task<PlanningReferencesResponse> PlanningReferencesAsync(
        PlanningReferencesRequest r,
        CancellationToken ct
    )
    {
        var enrollments = r.EnrollmentIds ?? [];
        var groups = r.GroupIds ?? [];
        var teachers = r.TeacherIds ?? [];
        if (enrollments.Length > 1000 || groups.Length > 1000 || teachers.Length > 1000)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        var authority = await AccessAsync(r.SchoolId, r.ActorUserId, ct);
        if (!authority.Administrator)
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(r.SchoolId, false, ct);
        var known = (await enrollmentRepository.ListAsync(ct)).Select(x => x.EnrollmentId).ToHashSet();
        if (enrollments.Any(x => !known.Contains(x)))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var ownGroups = (await trainingGroupRepository.ListAsync(ct)).Select(x => x.GroupId).ToHashSet();
        if (groups.Any(x => !ownGroups.Contains(x)))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var ineligible = new List<Guid>();
        if (teachers.Length > 0)
        {
            var memberships = await membershipRepository.ListInRoleAsync(SchoolRole.Teacher, ct);
            var current = memberships.Where(x => Current(x, clock.GetUtcNow())).Select(x => x.UserId).ToHashSet();
            var ever = memberships.Select(x => x.UserId).ToHashSet();
            foreach (var teacher in teachers.Distinct())
            {
                var binding = await activity.BindingAsync("Teacher", teacher, ct);
                if (!ever.Contains(binding.UserId))
                {
                    throw new ForbiddenException(FailureReasons.AccessDenied);
                }

                if (!binding.Active || !current.Contains(binding.UserId))
                {
                    ineligible.Add(teacher);
                }
            }
        }
        return new(true, r.SchoolId, r.ActorUserId, ineligible.Count > 0 ? ineligible.ToArray() : null);
    }

    public async Task<RuleScopeResponse> RuleScopeAsync(RuleScopeRequest r, CancellationToken ct)
    {
        var authority = await AccessAsync(r.SchoolId, r.ActorUserId, ct);
        if (!authority.RuleOwner)
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(r.SchoolId, false, ct);
        var known = r.ScopeKind switch
        {
            "School" => r.ScopeResourceId is null,
            "Branch" => r.ScopeResourceId is Guid branchId
                && await schoolRepository.FindBranchAsync(branchId, ct) is not null,
            "Group" => r.ScopeResourceId is Guid groupId
                && await trainingGroupRepository.FindAsync(groupId, ct) is not null,
            "Student" => r.ScopeResourceId is Guid studentId
                && (await enrollmentRepository.ListOfStudentAsync(studentId, ct)).Count > 0,
            "Instructor" => false, // Resolved below through authoritative global binding and School membership.
            _ => false,
        };
        if (r.ScopeKind == "Instructor" && r.ScopeResourceId is Guid teacher)
        {
            var binding = await activity.BindingAsync("Teacher", teacher, ct);
            known =
                binding.Active
                && (await membershipRepository.ListOfUserInRoleAsync(binding.UserId, SchoolRole.Teacher, ct)).Any(x =>
                    Current(x, clock.GetUtcNow())
                );
        }
        if (!known)
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        return new(true, r.SchoolId, r.ActorUserId, r.ScopeKind, r.ScopeResourceId);
    }
}
