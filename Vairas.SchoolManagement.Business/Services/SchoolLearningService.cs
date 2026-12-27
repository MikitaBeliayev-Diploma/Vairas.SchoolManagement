namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchoolLearningService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IMembershipReviewRepository membershipReviewRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    IOperationRepository operationRepository,
    IUserActivity activity,
    TimeProvider clock
) : ISchoolLearningService
{
    /// <summary>
    /// Tells LearningTracking what the caller may do with an enrollment or a group. The administrator is admitted to
    /// everything; a teacher as an assessor, as the teacher of the group or as the instructor of a lesson of the
    /// learner; a learner to their own enrollment. The answer holds for thirty seconds.
    /// </summary>
    public async Task<LearningAuthorityDto> AuthorityAsync(CheckLearningAuthorityCommand request, CancellationToken ct)
    {
        SchoolRules.Id(request.SchoolId);
        var began = clock.GetUtcNow();
        await using var transaction = await unitOfWork.BeginTransactionAsync(request.SchoolId, false, ct);
        var school = await schoolRepository.FindActiveAsync(request.SchoolId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        var now = await unitOfWork.NowAsync(ct);
        var roles = await CurrentRolesAsync(request.ActorUserId, now, ct);
        var admin = roles.Any(x => x.Role == SchoolRole.Administrator);
        var teacher = roles.Any(x => x.Role == SchoolRole.Teacher);
        var assessor = await HoldsAssessorAsync(roles, now, ct);
        StudentEnrollment? enrollment = null;
        StudentGroupMembership? association = null;
        // Conflicts about the enrollment are told only to a caller who is admitted to it (R.34): they are decided below the
        // admission check, so a caller without access cannot learn that the enrollment exists.
        FailureReason? conflict = null;
        if (request.EnrollmentId is Guid enrollmentId)
        {
            enrollment = await enrollmentRepository.FindAsync(enrollmentId, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            var current = (await trainingGroupRepository.ListAssociationsOfEnrollmentAsync(enrollmentId, ct))
                .Where(x => x.JoinedAt <= now && (x.LeftAt is null || x.LeftAt > now))
                .ToArray();
            if (current.Length > 1)
            {
                conflict = FailureReasons.AmbiguousProgrammeAssociation;
            }
            else
            {
                association = current.SingleOrDefault();
            }
        }

        var groupId = request.GroupId ?? association?.GroupId;
        var group = groupId is Guid id
            ? await trainingGroupRepository.FindAsync(id, ct) ?? throw new NotFoundException(FailureReasons.NotFound)
            : null;
        if (group is not null && enrollment is not null && group.CategoryCode != enrollment.CategoryCode)
        {
            conflict ??= FailureReasons.GroupCategoryMismatch;
        }

        var assigned = !admin && teacher && await IsTeacherOfGroupAsync(request, groupId, now, ct);
        // The instructor who gave a lesson to this learner is admitted for that learner even without a group assignment.
        // Learning Tracking asserts the lesson from its verified Scheduling source; School confirms the profile is the caller's.
        var lessonInstructor =
            !admin
            && teacher
            && !assigned
            && request.LessonInstructor
            && enrollment is not null
            && request.TeacherId is Guid instructorId
            && await IsProfileOfActorAsync("Teacher", instructorId, request.ActorUserId, ct);
        var self =
            !admin
            && enrollment is not null
            && roles.Any(x => x.Role == SchoolRole.Student)
            && await IsProfileOfActorAsync("Student", enrollment.StudentId, request.ActorUserId, ct);
        var integration = request.ActorUserId == Guid.Empty;
        var allowed =
            integration
            || admin
            || self
            || teacher && (assessor || assigned || lessonInstructor || enrollment is null && groupId is null);
        if (!allowed)
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        if (conflict is not null)
        {
            throw new ConflictException(conflict);
        }

        await RequireSettledAsync(request, began, ct);
        var latest = await operationRepository.FindAppliedCoordinationAsync(school.Revision, ct);
        return new(
            request.SchoolId,
            request.ActorUserId,
            request.EnrollmentId,
            enrollment?.StudentId,
            enrollment?.CategoryCode ?? group?.CategoryCode ?? "",
            enrollment?.Status.ToString() ?? "",
            school.Revision,
            enrollment?.Revision ?? 0,
            true,
            admin,
            teacher,
            assessor,
            self,
            assigned,
            groupId,
            association?.GroupId == groupId ? association?.AssociationProgramVersionId : null,
            group?.BranchId,
            began.AddSeconds(30),
            integration
                ? "authorized Learning workload metadata"
                : $"School revision {school.Revision}; current membership/Assessor grants",
            latest?.EffectiveFrom,
            latest is null ? null : "ProspectiveOnly"
        );
    }

    /// <summary>The memberships the caller has now. LearningTracking itself calls with no user and has none.</summary>
    private async Task<SchoolMembership[]> CurrentRolesAsync(Guid actorUserId, DateTimeOffset now, CancellationToken ct)
    {
        if (actorUserId == Guid.Empty)
        {
            return [];
        }

        var roles = await membershipRepository.ListOfUserAsync(actorUserId, ct);
        return roles.Where(x => SchoolRules.Effective(x, now)).ToArray();
    }

    private async Task<bool> HoldsAssessorAsync(SchoolMembership[] roles, DateTimeOffset now, CancellationToken ct)
    {
        var teacherMembershipIds = roles.Where(x => x.Role == SchoolRole.Teacher).Select(x => x.MembershipId).ToArray();
        var grants = await membershipRepository.ListGrantsOfPermissionAsync(
            teacherMembershipIds,
            Permission.Assessor,
            ct
        );
        return grants.Any(x => x.StartedAt <= now && (x.EndedAt is null || x.EndedAt > now));
    }

    /// <summary>
    /// The teacher profile must belong to the caller (same rule as document authority); a borrowed TeacherId never
    /// admits.
    /// </summary>
    private async Task<bool> IsTeacherOfGroupAsync(
        CheckLearningAuthorityCommand request,
        Guid? groupId,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        if (request.TeacherId is not Guid teacherId || groupId is not Guid id)
        {
            return false;
        }

        if (!await IsProfileOfActorAsync("Teacher", teacherId, request.ActorUserId, ct))
        {
            return false;
        }

        var assignments = await trainingGroupRepository.ListAssignmentsOfTeacherInGroupAsync(id, teacherId, ct);
        return assignments.Any(x => x.AssignedAt <= now && (x.EndedAt is null || x.EndedAt > now));
    }

    private async Task<bool> IsProfileOfActorAsync(string kind, Guid profileId, Guid actorUserId, CancellationToken ct)
    {
        var binding = await activity.BindingAsync(kind, profileId, ct);
        return binding.Active && binding.UserId == actorUserId;
    }

    /// <summary>
    /// A school in the middle of a change answers nothing new, and an answer that took the whole of its validity to
    /// work out is not given. Evidence-only validation is a read-only owner leaf used while School completes its own
    /// coordination; new Learning commands always request ordinary admission and stay blocked by a pending change.
    /// </summary>
    private async Task RequireSettledAsync(
        CheckLearningAuthorityCommand request,
        DateTimeOffset began,
        CancellationToken ct
    )
    {
        if (
            request.ActorUserId != Guid.Empty
            && !request.EvidenceRevalidation
            && (await operationRepository.ListPendingCoordinationAsync(ct)).Count > 0
        )
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        if (clock.GetUtcNow() >= began.AddSeconds(30))
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }
    }

    public async Task<LearningPlanningResourcesDto> ResourcesAsync(
        ListPlanningResourcesCommand request,
        CancellationToken ct
    )
    {
        var authority = await AuthorityAsync(
            new(request.SchoolId, request.ActorUserId, request.EnrollmentId, request.TeacherId, request.GroupId),
            ct
        );
        if (
            !authority.Administrator
            || authority.GroupId is not Guid groupId
            || authority.BranchId is not Guid branch
            || request.EnrollmentId is not null && authority.EnrollmentStatus != "Active"
        )
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(request.SchoolId, false, ct);
        var now = await unitOfWork.NowAsync(ct);
        var assignments = await trainingGroupRepository.ListAssignmentsOfGroupAsync(groupId, ct);
        var teachers = assignments
            .Where(x => x.AssignedAt <= now && (x.EndedAt is null || x.EndedAt > now))
            .Select(x => x.TeacherId)
            .Distinct()
            .Order()
            .ToArray();
        LearningParticipantDto[] participants;
        if (request.EnrollmentId is Guid enrollment)
        {
            participants = [new(enrollment, authority.StudentId!.Value)];
        }
        else
        {
            var associations = await trainingGroupRepository.ListAssociationsOfGroupAsync(groupId, ct);
            var ids = associations
                .Where(x => x.JoinedAt <= now && (x.LeftAt is null || x.LeftAt > now))
                .Select(x => x.EnrollmentId)
                .ToArray();
            participants = (await enrollmentRepository.ListActiveByIdsAsync(ids, ct))
                .Select(x => new LearningParticipantDto(x.EnrollmentId, x.StudentId))
                .OrderBy(x => x.EnrollmentId)
                .ToArray();
        }
        if (
            participants.Length == 0
            || participants.Select(x => x.StudentId).Distinct().Count() != participants.Length
            || teachers.Length == 0
        )
        {
            throw new ConflictException(FailureReasons.PlanningResourcesIncomplete);
        }

        await IdentityHolds.RequireNoneAsync(
            membershipReviewRepository,
            participants.Select(x => x.EnrollmentId).ToArray(),
            true,
            ct
        );
        return new(request.SchoolId, authority.Category, branch, teachers, participants, authority.ValidUntil);
    }
}
