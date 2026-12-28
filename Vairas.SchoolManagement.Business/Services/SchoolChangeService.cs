namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchoolChangeService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    ITrainingGroupRepository trainingGroupRepository,
    IEnrollmentRepository enrollmentRepository,
    IInvitationRepository invitationRepository,
    IOperationRepository operationRepository,
    ISchoolChangeValidator validator,
    ISchedulingTransitionBuilder transitions,
    ISchoolChangeCoordinator coordinator,
    IUserActivity activity,
    SchoolAccessOptions access,
    ISchoolSchedulingClient scheduling,
    TimeProvider clock,
    ILearningCompletionClient? learning = null
) : ISchoolChangeService
{
    /// <summary>
    /// A change that Scheduling has to agree to. It is recorded first and then carried through, and the same command
    /// sent again continues the change it already recorded. The owners of the people and of the programme it names
    /// are asked before anything is recorded, outside a transaction.
    /// </summary>
    public async Task<SchoolChangeDto> ChangeAsync(
        Guid school,
        Guid operation,
        SchoolChangeCommand request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(school);
        SchoolRules.Id(operation);
        CommandRules.Fresh(actor, clock.GetUtcNow());
        if (!scheduling.Enabled)
        {
            throw new ServiceUnavailableException(FailureReasons.ActivationIntegrationNotReady);
        }

        var fingerprint = CommandRules.Fingerprint("Coordinate:" + request.Kind, request.TargetId, request, actor);
        await activity.RequireActiveAsync(actor.UserId, ct);
        if (await IsRecordedAsync(school, operation, request, fingerprint, actor, ct))
        {
            return await coordinator.ResumeAsync(school, operation, ct);
        }

        var targetUserId = await BoundUserAsync(request, ct);
        request =
            request.Kind == SchoolChangeKinds.AcceptInvitation
                ? await WithInvitationAsync(school, request, actor, ct)
                : request with
                {
                    UserId = targetUserId,
                };
        if (request.Kind == SchoolChangeKinds.EndMembership)
        {
            request = await transitions.ResolveMembershipResourceAsync(school, request, actor, ct);
        }

        await RequireProgrammeOfGroupAsync(school, request, ct);
        await RequireCompletionAsync(school, request, ct);
        await RequireActiveGranteeAsync(school, request, actor, ct);
        await RecordAsync(school, operation, request, fingerprint, actor, ct);
        return await coordinator.ResumeAsync(school, operation, ct);
    }

    /// <summary>
    /// Whether this command was recorded before. If it was not, only a current administrator or the platform operator
    /// goes on: everyone else gets the same 404 before any owner is asked about the student, teacher, group or
    /// programme the command names (AC-006). An invitation is accepted by its target, who needs no such role.
    /// </summary>
    private async Task<bool> IsRecordedAsync(
        Guid school,
        Guid operation,
        SchoolChangeCommand request,
        string fingerprint,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var recorded = await operationRepository.FindCoordinationAsync(operation, ct);
        if (recorded is not null)
        {
            if (recorded.Fingerprint != fingerprint || recorded.ActorUserId != actor.UserId)
            {
                throw new ConflictException(FailureReasons.IdempotencyKeyReused);
            }

            return true;
        }

        if (request.Kind == SchoolChangeKinds.AcceptInvitation || access.IsPlatformOperator(actor.UserId))
        {
            return false;
        }

        var now = await unitOfWork.NowAsync(ct);
        var roles = await membershipRepository.ListOfUserInRoleAsync(actor.UserId, SchoolRole.Administrator, ct);
        if (!roles.Any(x => SchoolRules.Effective(x, now)))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        return false;
    }

    /// <summary>The user behind the student or the teacher the command names; the teacher wins when both are named.</summary>
    private async Task<Guid?> BoundUserAsync(SchoolChangeCommand request, CancellationToken ct)
    {
        Guid? userId = null;
        if (request.StudentId is Guid studentId)
        {
            var binding = await activity.BindingAsync(ProfileKinds.Student, studentId, ct);
            if (!binding.Active)
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            userId = binding.UserId;
        }

        if (request.TeacherId is Guid teacherId)
        {
            var binding = await activity.BindingAsync(ProfileKinds.Teacher, teacherId, ct);
            if (!binding.Active)
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            userId = binding.UserId;
        }

        return userId;
    }

    /// <summary>
    /// The role and the category come from the invitation and the person from the actor, whatever the request said.
    /// Whoever issued the invitation must still be an active user, and the actor needs the profile of the role.
    /// </summary>
    private async Task<SchoolChangeCommand> WithInvitationAsync(
        Guid school,
        SchoolChangeCommand request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var invitation = await invitationRepository.FindOfTargetAsync(request.TargetId, actor.UserId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        var issued = await operationRepository.FindAsync(invitation.IssuedOperationId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        await activity.RequireActiveAsync(issued.ActorUserId, ct);
        if (
            invitation.Role == SchoolRole.Student && actor.StudentId is null
            || invitation.Role == SchoolRole.Teacher && actor.TeacherId is null
            || invitation.Role == SchoolRole.Administrator && actor.AdministratorId is null
        )
        {
            throw new UnprocessableEntityException(FailureReasons.ProfileRequired);
        }

        return request with
        {
            StudentId = invitation.Role == SchoolRole.Student ? actor.StudentId : null,
            UserId = actor.UserId,
            Status = invitation.Role.ToString(),
            Category = invitation.CategoryCode,
        };
    }

    /// <summary>
    /// A learner joins a group under a programme version that Scheduling confirms for that group. A group of another
    /// school, or none, is refused here, before Scheduling is asked anything about it (AC-006). So is an enrollment
    /// that has ended: the owner of the programme has no answer for it and would look unavailable (AC-005).
    /// </summary>
    private async Task RequireProgrammeOfGroupAsync(Guid school, SchoolChangeCommand request, CancellationToken ct)
    {
        if (request.Kind != SchoolChangeKinds.AssignGroup)
        {
            return;
        }

        if (request.GroupId is not Guid groupId || request.ProgramVersionId is not Guid programVersionId)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        await using (var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct))
        {
            if (await trainingGroupRepository.FindOpenAsync(groupId, ct) is null)
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            var enrollment = await enrollmentRepository.FindAsync(request.TargetId, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            if (enrollment.Status != EnrollmentStatus.Active)
            {
                throw new ConflictException(FailureReasons.RevisionConflict);
            }
        }

        await scheduling.ValidateProgrammeAsync(school, request.TargetId, groupId, programVersionId, ct);
    }

    /// <summary>An enrollment ends as completed only while LearningTracking confirms the learner has completed it.</summary>
    private async Task RequireCompletionAsync(Guid school, SchoolChangeCommand request, CancellationToken ct)
    {
        if (request.Kind != SchoolChangeKinds.EndEnrollment || request.Status != "Completed")
        {
            return;
        }

        if (learning is null)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        await learning.RequireCurrentCompletionAsync(school, request.TargetId, ct);
    }

    /// <summary>Permissions are the platform operator's to give, and only to a user who is still active.</summary>
    private async Task RequireActiveGranteeAsync(
        Guid school,
        SchoolChangeCommand request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        if (request.Kind is not (SchoolChangeKinds.GrantPermission or SchoolChangeKinds.RevokePermission))
        {
            return;
        }

        if (!access.IsPlatformOperator(actor.UserId))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var membership =
            request.Kind == SchoolChangeKinds.GrantPermission
                ? await membershipRepository.FindAsync(request.TargetId, ct)
                : null;
        if (membership is not null)
        {
            await activity.RequireActiveAsync(membership.UserId, ct);
        }
    }

    /// <summary>
    /// Validates the change against the school as it is under the lock and records it as pending, with the revision
    /// the school will have once it is applied. A school carries one unfinished change at a time.
    /// </summary>
    private async Task RecordAsync(
        Guid school,
        Guid operation,
        SchoolChangeCommand request,
        string fingerprint,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct);
        var recorded = await operationRepository.FindCoordinationAsync(operation, ct);
        if (recorded is not null)
        {
            // The same command arrived twice at once and the other request recorded it first.
            if (recorded.Fingerprint != fingerprint || recorded.ActorUserId != actor.UserId)
            {
                throw new ConflictException(FailureReasons.IdempotencyKeyReused);
            }

            return;
        }

        // An Idempotency-Key already used by a different School command is a client error (409), never a server failure.
        if (await operationRepository.FindAsync(operation, ct) is not null)
        {
            throw new ConflictException(FailureReasons.IdempotencyKeyReused);
        }

        var row = await schoolRepository.FindAsync(school, ct) ?? throw new NotFoundException(FailureReasons.NotFound);
        var now = await unitOfWork.NowAsync(ct);
        if ((await operationRepository.ListPendingCoordinationAsync(ct)).Count > 0)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        await validator.ValidateAsync(school, request, actor.UserId, now, ct);
        operationRepository.Add(
            new SchoolCoordination
            {
                SchoolId = school,
                OperationId = operation,
                ActorUserId = actor.UserId,
                Fingerprint = fingerprint,
                CommandJson = CoordinationWire.Save(request),
                BeforeRevision = row.Revision,
                AfterRevision = row.Revision + 1,
                EffectiveFrom = now,
                ResultId = Guid.NewGuid(),
            }
        );
        operationRepository.Add(
            new SchoolOperation
            {
                SchoolId = school,
                OperationId = operation,
                CommandName = "Coordinate:" + request.Kind,
                TargetKind = request.Kind,
                TargetId = request.TargetId,
                ExpectedRevision = request.ExpectedRevision > 0 ? request.ExpectedRevision : null,
                CoordinationRequired = true,
                ExpectedSchoolRevision = row.Revision,
                ActorUserId = actor.UserId,
                Channel = OperationChannel.Web,
                Status = OperationStatus.Pending,
                RequestFingerprint = fingerprint,
                RequestedAt = now,
                AuthorityBasis = access.IsPlatformOperator(actor.UserId)
                    ? "configured platform operator"
                    : "current School authority",
            }
        );
        await transaction.CommitAsync(ct);
    }

    public async Task<SchoolChangeDto> OutcomeAsync(
        Guid school,
        Guid operation,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        CommandRules.Fresh(actor, clock.GetUtcNow());
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var row = await operationRepository.FindCoordinationAsync(operation, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (row.ActorUserId != actor.UserId && !access.IsPlatformOperator(actor.UserId))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        return row.ToDto();
    }

    public async Task<SchedulingDecisionDto> DecisionAsync(Guid school, Guid operation, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var row = await operationRepository.FindCoordinationAsync(operation, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        return new(
            school,
            operation,
            row.BeforeRevision,
            row.AfterRevision,
            row.PayloadHash,
            row.State is CoordinationStates.LocalApplied or CoordinationStates.Committed,
            row.State == CoordinationStates.AbortPending ? CoordinationStates.Aborted : row.State
        );
    }
}
