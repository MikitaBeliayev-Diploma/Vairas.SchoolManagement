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
    public async Task ValidateChange(
        Guid school,
        SchoolChangeRequest r,
        Guid actor,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var roles = await membershipRepository.ListOfUserAsync(actor, ct);
        if (
            r.Kind != "AcceptInvitation"
            && !access.IsPlatformOperator(actor)
            && !roles.Any(x => x.Role == SchoolRole.Administrator && SchoolRules.Effective(x, now))
        )
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        switch (r.Kind)
        {
            case "CreateEnrollment":
                if (r.StudentId is null || r.UserId is null || string.IsNullOrWhiteSpace(r.Category))
                {
                    throw new BadRequestException(FailureReasons.ValidationFailed);
                }

                if (
                    (
                        await enrollmentRepository.ListActiveOfStudentInCategoryAsync(r.StudentId.Value, r.Category, ct)
                    ).Count > 0
                )
                {
                    throw new ConflictException(FailureReasons.EnrollmentExists);
                }

                break;
            case "AcceptInvitation":
                var i = await invitationRepository.FindOfTargetAsync(r.TargetId, actor, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                SchoolRules.Match(r.ExpectedRevision, i.Revision);
                SchoolRules.Pending(i, now);
                var issuer = await operationRepository.FindAsync(i.IssuedOperationId, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                if (
                    !access.IsPlatformOperator(issuer.ActorUserId)
                    && !(
                        await membershipRepository.ListOfUserInRoleAsync(
                            issuer.ActorUserId,
                            SchoolRole.Administrator,
                            ct
                        )
                    ).Any(x => SchoolRules.Effective(x, now))
                )
                {
                    throw new ForbiddenException(FailureReasons.AccessDenied);
                }

                break;
            case "EndEnrollment":
            case "AssignGroup":
            case "RemoveGroup":
                var e = await enrollmentRepository.FindAsync(r.TargetId, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                SchoolRules.Match(r.ExpectedRevision, e.Revision);
                if (e.Status != EnrollmentStatus.Active)
                {
                    throw new ConflictException(FailureReasons.RevisionConflict);
                }

                if (r.Kind == "EndEnrollment" && r.Status == "Completed" && learning is null)
                {
                    throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
                }

                if (
                    r.Kind == "EndEnrollment"
                    && r.Status is not ("Completed" or "Withdrawn" or "Transferred" or "Cancelled")
                )
                {
                    throw new BadRequestException(FailureReasons.ValidationFailed);
                }

                if (r.Kind == "AssignGroup" || r.Kind == "RemoveGroup")
                {
                    var g = (
                        r.GroupId is Guid groupId ? await trainingGroupRepository.FindOpenAsync(groupId, ct) : null
                    ) ?? throw new NotFoundException(FailureReasons.NotFound);
                    if (g.CategoryCode != e.CategoryCode)
                    {
                        throw new ConflictException(FailureReasons.CategoryMismatch);
                    }

                    var assigned = await trainingGroupRepository.ListOpenAssociationsOfEnrollmentAsync(
                        e.EnrollmentId,
                        ct
                    );
                    if (r.Kind == "AssignGroup" && assigned.Count > 0)
                    {
                        throw new ConflictException(FailureReasons.GroupReassignmentRequiresRemoval);
                    }

                    if (r.Kind == "RemoveGroup" && !assigned.Any(x => x.GroupId == g.GroupId))
                    {
                        throw new NotFoundException(FailureReasons.NotFound);
                    }
                }
                if (
                    r.Kind == "EndEnrollment"
                    && (await trainingGroupRepository.ListOpenAssociationsOfEnrollmentAsync(e.EnrollmentId, ct)).Count
                        > 0
                )
                {
                    throw new ConflictException(FailureReasons.RemoveGroupFirst);
                }

                break;
            case "EndMembership":
            case "GrantPermission":
                var m = await membershipRepository.FindAsync(r.TargetId, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                if (!SchoolRules.Effective(m, now))
                {
                    throw new ConflictException(FailureReasons.RevisionConflict);
                }

                if (r.Kind == "EndMembership")
                {
                    SchoolRules.Match(r.ExpectedRevision, m.Revision);
                }
                else if (
                    !access.IsPlatformOperator(actor)
                    || r.Permission is not ("SchoolRuleOwner" or "Assessor")
                    || (
                        r.Permission == "SchoolRuleOwner"
                            ? m.Role != SchoolRole.Administrator
                            : m.Role != SchoolRole.Teacher
                    )
                )
                {
                    throw new ForbiddenException(FailureReasons.AccessDenied);
                }
                else if (
                    (await membershipRepository.ListOpenGrantsAsync(m.MembershipId, ct)).Any(x =>
                        x.Permission.ToString() == r.Permission
                    )
                )
                {
                    // The database allows one grant of a permission at a time; saying so here keeps the change from
                    // being recorded and then failing when it is applied.
                    throw new ConflictException(FailureReasons.RelationshipConflict);
                }

                break;
            case "RevokePermission":
                if (!access.IsPlatformOperator(actor))
                {
                    throw new ForbiddenException(FailureReasons.AccessDenied);
                }

                if (await membershipRepository.FindOpenGrantAsync(r.TargetId, ct) is null)
                {
                    throw new NotFoundException(FailureReasons.NotFound);
                }

                break;
            case "AssignTeacher":
                var group = await trainingGroupRepository.FindAsync(r.TargetId, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                SchoolRules.Match(r.ExpectedRevision, group.Revision);
                if (
                    r.UserId is not Guid teacherUser
                    || !(await membershipRepository.ListOfUserInRoleAsync(teacherUser, SchoolRole.Teacher, ct)).Any(x =>
                        SchoolRules.Effective(x, now)
                    )
                )
                {
                    throw new ForbiddenException(FailureReasons.AccessDenied);
                }

                break;
            case "SchoolStatus":
                var schoolRow = await schoolRepository.FindAsync(school, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                SchoolRules.Match(r.ExpectedRevision, schoolRow.Revision);
                if (r.Status is not ("Active" or "Inactive"))
                {
                    throw new BadRequestException(FailureReasons.ValidationFailed);
                }

                break;
            case "BranchStatus":
                var branch = await schoolRepository.FindBranchAsync(r.TargetId, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                SchoolRules.Match(r.ExpectedRevision, branch.Revision);
                if (r.Status is not ("Active" or "Inactive"))
                {
                    throw new BadRequestException(FailureReasons.ValidationFailed);
                }

                break;
            default:
                throw new BadRequestException(FailureReasons.ValidationFailed);
        }
    }
}
