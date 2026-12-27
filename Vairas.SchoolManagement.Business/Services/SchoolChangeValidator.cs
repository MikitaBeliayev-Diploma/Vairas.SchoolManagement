namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchoolChangeValidator(
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    IInvitationRepository invitationRepository,
    IOperationRepository operationRepository,
    SchoolAccessOptions access,
    ILearningCompletionClient? learning = null
) : ISchoolChangeValidator
{
    /// <summary>
    /// Runs inside the writing transaction that records the change, so what it reads cannot change before the change
    /// is recorded.
    /// </summary>
    public async Task ValidateAsync(
        Guid schoolId,
        SchoolChangeCommand request,
        Guid actorUserId,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        await RequireAdministratorAsync(request, actorUserId, now, ct);
        await (
            request.Kind switch
            {
                SchoolChangeKinds.CreateEnrollment => ValidateNewEnrollmentAsync(request, ct),
                SchoolChangeKinds.AcceptInvitation => ValidateAcceptanceAsync(request, actorUserId, now, ct),
                SchoolChangeKinds.EndEnrollment => ValidateEnrollmentEndAsync(request, ct),
                SchoolChangeKinds.AssignGroup or SchoolChangeKinds.RemoveGroup => ValidateGroupChangeAsync(request, ct),
                SchoolChangeKinds.EndMembership => ValidateMembershipEndAsync(request, now, ct),
                SchoolChangeKinds.GrantPermission => ValidatePermissionGrantAsync(request, actorUserId, now, ct),
                SchoolChangeKinds.RevokePermission => ValidatePermissionRevocationAsync(request, actorUserId, ct),
                SchoolChangeKinds.AssignTeacher => ValidateTeacherAssignmentAsync(request, now, ct),
                SchoolChangeKinds.SchoolStatus => ValidateSchoolStatusAsync(schoolId, request, ct),
                SchoolChangeKinds.BranchStatus => ValidateBranchStatusAsync(request, ct),
                _ => throw new BadRequestException(FailureReasons.ValidationFailed),
            }
        );
    }

    /// <summary>Anyone but an administrator or the platform operator learns nothing; an invitation is its target's own.</summary>
    private async Task RequireAdministratorAsync(
        SchoolChangeCommand request,
        Guid actorUserId,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var roles = await membershipRepository.ListOfUserAsync(actorUserId, ct);
        if (
            request.Kind != SchoolChangeKinds.AcceptInvitation
            && !access.IsPlatformOperator(actorUserId)
            && !roles.Any(x => x.Role == SchoolRole.Administrator && SchoolRules.Effective(x, now))
        )
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }
    }

    private async Task ValidateNewEnrollmentAsync(SchoolChangeCommand request, CancellationToken ct)
    {
        if (
            request.StudentId is not Guid studentId
            || request.UserId is null
            || string.IsNullOrWhiteSpace(request.Category)
        )
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        var active = await enrollmentRepository.ListActiveOfStudentInCategoryAsync(studentId, request.Category, ct);
        if (active.Count > 0)
        {
            throw new ConflictException(FailureReasons.EnrollmentExists);
        }
    }

    /// <summary>The invitation is still pending and whoever issued it still has the right to invite.</summary>
    private async Task ValidateAcceptanceAsync(
        SchoolChangeCommand request,
        Guid actorUserId,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var invitation = await invitationRepository.FindOfTargetAsync(request.TargetId, actorUserId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        SchoolRules.Match(request.ExpectedRevision, invitation.Revision);
        SchoolRules.Pending(invitation, now);
        var issued = await operationRepository.FindAsync(invitation.IssuedOperationId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (access.IsPlatformOperator(issued.ActorUserId))
        {
            return;
        }

        var issuerRoles = await membershipRepository.ListOfUserInRoleAsync(
            issued.ActorUserId,
            SchoolRole.Administrator,
            ct
        );
        if (!issuerRoles.Any(x => SchoolRules.Effective(x, now)))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }
    }

    private async Task ValidateEnrollmentEndAsync(SchoolChangeCommand request, CancellationToken ct)
    {
        var enrollment = await ActiveEnrollmentAsync(request, ct);
        if (request.Status == "Completed" && learning is null)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        if (request.Status is not ("Completed" or "Withdrawn" or "Transferred" or "Cancelled"))
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        var groups = await trainingGroupRepository.ListOpenAssociationsOfEnrollmentAsync(enrollment.EnrollmentId, ct);
        if (groups.Count > 0)
        {
            throw new ConflictException(FailureReasons.RemoveGroupFirst);
        }
    }

    /// <summary>An enrollment is in one group at a time and only in a group of its own category.</summary>
    private async Task ValidateGroupChangeAsync(SchoolChangeCommand request, CancellationToken ct)
    {
        var enrollment = await ActiveEnrollmentAsync(request, ct);
        var group = (request.GroupId is Guid groupId ? await trainingGroupRepository.FindOpenAsync(groupId, ct) : null)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (group.CategoryCode != enrollment.CategoryCode)
        {
            throw new ConflictException(FailureReasons.CategoryMismatch);
        }

        var assigned = await trainingGroupRepository.ListOpenAssociationsOfEnrollmentAsync(enrollment.EnrollmentId, ct);
        if (request.Kind == SchoolChangeKinds.AssignGroup && assigned.Count > 0)
        {
            throw new ConflictException(FailureReasons.GroupReassignmentRequiresRemoval);
        }

        if (request.Kind == SchoolChangeKinds.RemoveGroup && !assigned.Any(x => x.GroupId == group.GroupId))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }
    }

    private async Task<StudentEnrollment> ActiveEnrollmentAsync(SchoolChangeCommand request, CancellationToken ct)
    {
        var enrollment = await enrollmentRepository.FindAsync(request.TargetId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        SchoolRules.Match(request.ExpectedRevision, enrollment.Revision);
        if (enrollment.Status != EnrollmentStatus.Active)
        {
            throw new ConflictException(FailureReasons.RevisionConflict);
        }

        return enrollment;
    }

    private async Task ValidateMembershipEndAsync(SchoolChangeCommand request, DateTimeOffset now, CancellationToken ct)
    {
        var membership = await CurrentMembershipAsync(request, now, ct);
        SchoolRules.Match(request.ExpectedRevision, membership.Revision);
    }

    /// <summary>
    /// Only the platform operator grants a permission: the owner of the school rules to an administrator, the
    /// assessor to a teacher.
    /// </summary>
    private async Task ValidatePermissionGrantAsync(
        SchoolChangeCommand request,
        Guid actorUserId,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var membership = await CurrentMembershipAsync(request, now, ct);
        var requiredRole = request.Permission == "SchoolRuleOwner" ? SchoolRole.Administrator : SchoolRole.Teacher;
        if (
            !access.IsPlatformOperator(actorUserId)
            || request.Permission is not ("SchoolRuleOwner" or "Assessor")
            || membership.Role != requiredRole
        )
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var held = await membershipRepository.ListOpenGrantsAsync(membership.MembershipId, ct);
        if (held.Any(x => x.Permission.ToString() == request.Permission))
        {
            // The database allows one grant of a permission at a time; saying so here keeps the change from
            // being recorded and then failing when it is applied.
            throw new ConflictException(FailureReasons.RelationshipConflict);
        }
    }

    private async Task<SchoolMembership> CurrentMembershipAsync(
        SchoolChangeCommand request,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var membership = await membershipRepository.FindAsync(request.TargetId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (!SchoolRules.Effective(membership, now))
        {
            throw new ConflictException(FailureReasons.RevisionConflict);
        }

        return membership;
    }

    private async Task ValidatePermissionRevocationAsync(
        SchoolChangeCommand request,
        Guid actorUserId,
        CancellationToken ct
    )
    {
        if (!access.IsPlatformOperator(actorUserId))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        if (await membershipRepository.FindOpenGrantAsync(request.TargetId, ct) is null)
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }
    }

    private async Task ValidateTeacherAssignmentAsync(
        SchoolChangeCommand request,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var group = await trainingGroupRepository.FindAsync(request.TargetId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        SchoolRules.Match(request.ExpectedRevision, group.Revision);
        if (request.UserId is not Guid teacherUserId)
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var teacherRoles = await membershipRepository.ListOfUserInRoleAsync(teacherUserId, SchoolRole.Teacher, ct);
        if (!teacherRoles.Any(x => SchoolRules.Effective(x, now)))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }
    }

    private async Task ValidateSchoolStatusAsync(Guid schoolId, SchoolChangeCommand request, CancellationToken ct)
    {
        var school = await schoolRepository.FindAsync(schoolId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        SchoolRules.Match(request.ExpectedRevision, school.Revision);
        if (request.Status is not ("Active" or "Inactive"))
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }
    }

    private async Task ValidateBranchStatusAsync(SchoolChangeCommand request, CancellationToken ct)
    {
        var branch = await schoolRepository.FindBranchAsync(request.TargetId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        SchoolRules.Match(request.ExpectedRevision, branch.Revision);
        if (request.Status is not ("Active" or "Inactive"))
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }
    }
}
