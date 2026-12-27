namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchedulingReferenceService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    ISchedulingAuthorityService schedulingAuthority,
    IUserActivity activity,
    TimeProvider clock
) : ISchedulingReferenceService
{
    /// <summary>
    /// AC-010: a draft may name only enrollments, groups and teachers of its own school. The answer does not say which
    /// reference failed, so a foreign identifier is indistinguishable from an unknown one.
    /// </summary>
    public async Task<PlanningReferencesDto> PlanningReferencesAsync(
        CheckPlanningReferencesCommand request,
        CancellationToken ct
    )
    {
        var enrollments = request.EnrollmentIds ?? [];
        var groups = request.GroupIds ?? [];
        var teachers = request.TeacherIds ?? [];
        if (enrollments.Length > 1000 || groups.Length > 1000 || teachers.Length > 1000)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        var authority = await schedulingAuthority.AccessAsync(request.SchoolId, request.ActorUserId, ct);
        if (!authority.Administrator)
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(request.SchoolId, false, ct);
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
            var current = memberships
                .Where(x => SchoolRules.Effective(x, clock.GetUtcNow()))
                .Select(x => x.UserId)
                .ToHashSet();
            var ever = memberships.Select(x => x.UserId).ToHashSet();
            foreach (var teacher in teachers.Distinct())
            {
                var binding = await activity.BindingAsync(ProfileKinds.Teacher, teacher, ct);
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
        return new(true, request.SchoolId, request.ActorUserId, ineligible.Count > 0 ? ineligible.ToArray() : null);
    }

    public async Task<RuleScopeDto> RuleScopeAsync(CheckRuleScopeCommand request, CancellationToken ct)
    {
        var authority = await schedulingAuthority.AccessAsync(request.SchoolId, request.ActorUserId, ct);
        if (!authority.RuleOwner)
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(request.SchoolId, false, ct);
        var known = request.ScopeKind switch
        {
            "School" => request.ScopeResourceId is null,
            "Branch" => request.ScopeResourceId is Guid branchId
                && await schoolRepository.FindBranchAsync(branchId, ct) is not null,
            "Group" => request.ScopeResourceId is Guid groupId
                && await trainingGroupRepository.FindAsync(groupId, ct) is not null,
            "Student" => request.ScopeResourceId is Guid studentId
                && (await enrollmentRepository.ListOfStudentAsync(studentId, ct)).Count > 0,
            "Instructor" => false, // Resolved below through authoritative global binding and School membership.
            _ => false,
        };
        if (request.ScopeKind == "Instructor" && request.ScopeResourceId is Guid teacher)
        {
            var binding = await activity.BindingAsync(ProfileKinds.Teacher, teacher, ct);
            known =
                binding.Active
                && (await membershipRepository.ListOfUserInRoleAsync(binding.UserId, SchoolRole.Teacher, ct)).Any(x =>
                    SchoolRules.Effective(x, clock.GetUtcNow())
                );
        }
        if (!known)
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        return new(true, request.SchoolId, request.ActorUserId, request.ScopeKind, request.ScopeResourceId);
    }
}
