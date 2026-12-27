namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchoolChangeService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    ITrainingGroupRepository trainingGroupRepository,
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
    public async Task<SchoolChangeResponse> ChangeAsync(
        Guid school,
        Guid operation,
        SchoolChangeRequest request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(school);
        SchoolRules.Id(operation);
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        if (!scheduling.Enabled)
        {
            throw new ServiceUnavailableException(FailureReasons.ActivationIntegrationNotReady);
        }

        var fingerprint = SchoolRules.Fingerprint("Coordinate:" + request.Kind, request.TargetId, request, actor);
        await activity.RequireActiveAsync(actor.UserId, ct);
        bool recorded;
        await using (var replay = await unitOfWork.BeginTransactionAsync(school, false, ct))
        {
            var saved = await operationRepository.FindCoordinationAsync(operation, ct);
            if (saved is not null && (saved.Fingerprint != fingerprint || saved.ActorUserId != actor.UserId))
            {
                throw new ConflictException(FailureReasons.IdempotencyKeyReused);
            }

            recorded = saved is not null;
            // AC-006: only a current administrator (or the platform operator) learns anything about the referenced
            // student, teacher, group or programme; everyone else gets the same 404 before any owner is asked.
            if (!recorded && request.Kind != "AcceptInvitation" && !access.IsPlatformOperator(actor.UserId))
            {
                var now = await unitOfWork.NowAsync(ct);
                if (
                    !(await membershipRepository.ListOfUserInRoleAsync(actor.UserId, SchoolRole.Administrator, ct)).Any(
                        x => SchoolRules.Effective(x, now)
                    )
                )
                {
                    throw new NotFoundException(FailureReasons.NotFound);
                }
            }
        }
        // The same command sent again continues the change it already recorded.
        if (recorded)
        {
            return await coordinator.ResumeAsync(school, operation, ct);
        }

        Guid? targetUser = null;
        if (request.StudentId is Guid student)
        {
            var binding = await activity.BindingAsync("Student", student, ct);
            if (!binding.Active)
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            targetUser = binding.UserId;
        }
        if (request.TeacherId is Guid teacher)
        {
            var binding = await activity.BindingAsync("Teacher", teacher, ct);
            if (!binding.Active)
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            targetUser = binding.UserId;
        }
        if (request.Kind == "AcceptInvitation")
        {
            await using var read = await unitOfWork.BeginTransactionAsync(school, false, ct);
            var invitation = await invitationRepository.FindOfTargetAsync(request.TargetId, actor.UserId, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            var issuer = await operationRepository.FindAsync(invitation.IssuedOperationId, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            await activity.RequireActiveAsync(issuer.ActorUserId, ct);
            if (
                invitation.Role == SchoolRole.Student && actor.StudentId is null
                || invitation.Role == SchoolRole.Teacher && actor.TeacherId is null
                || invitation.Role == SchoolRole.Administrator && actor.AdministratorId is null
            )
            {
                throw new UnprocessableEntityException(FailureReasons.ProfileRequired);
            }

            request = request with
            {
                StudentId = invitation.Role == SchoolRole.Student ? actor.StudentId : null,
                UserId = actor.UserId,
                Status = invitation.Role.ToString(),
                Category = invitation.CategoryCode,
            };
        }
        else
        {
            request = request with { UserId = targetUser };
        }

        if (request.Kind == "EndMembership")
        {
            request = await transitions.ResolveMembershipResourceAsync(school, request, actor, ct);
        }

        if (request.Kind == "AssignGroup")
        {
            if (request.GroupId is not Guid group || request.ProgramVersionId is not Guid programme)
            {
                throw new BadRequestException(FailureReasons.ValidationFailed);
            }
            // A group of another school (or none) is denied here, before Learning is asked anything about it (AC-006).
            await using (var local = await unitOfWork.BeginTransactionAsync(school, false, ct))
            {
                if (await trainingGroupRepository.FindOpenAsync(group, ct) is null)
                {
                    throw new NotFoundException(FailureReasons.NotFound);
                }
            }

            await scheduling.ValidateProgrammeAsync(school, request.TargetId, group, programme, ct);
        }
        if (request.Kind == "EndEnrollment" && request.Status == "Completed")
        {
            if (learning is null)
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }

            await learning.RequireCurrentCompletionAsync(school, request.TargetId, ct);
        }
        if (request.Kind is "GrantPermission" or "RevokePermission")
        {
            if (!access.IsPlatformOperator(actor.UserId))
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            await using var read = await unitOfWork.BeginTransactionAsync(school, false, ct);
            var membership =
                request.Kind == "GrantPermission" ? await membershipRepository.FindAsync(request.TargetId, ct) : null;
            if (membership is not null)
            {
                await activity.RequireActiveAsync(membership.UserId, ct);
            }
        }
        await using (var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct))
        {
            var old = await operationRepository.FindCoordinationAsync(operation, ct);
            if (old is not null)
            {
                if (old.Fingerprint != fingerprint || old.ActorUserId != actor.UserId)
                {
                    throw new ConflictException(FailureReasons.IdempotencyKeyReused);
                }
            }
            else
            {
                // An Idempotency-Key already used by a different School command is a client error (409), never a server failure.
                if (await operationRepository.FindAsync(operation, ct) is not null)
                {
                    throw new ConflictException(FailureReasons.IdempotencyKeyReused);
                }

                var row = await schoolRepository.FindAsync(school, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                var now = await unitOfWork.NowAsync(ct);
                if ((await operationRepository.ListPendingCoordinationAsync(ct)).Count > 0)
                {
                    throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
                }

                await validator.ValidateAsync(school, request, actor.UserId, now, ct);
                var result = Guid.NewGuid();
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
                        ResultId = result,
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
        }
        return await coordinator.ResumeAsync(school, operation, ct);
    }

    public async Task<SchoolChangeResponse> OutcomeAsync(
        Guid school,
        Guid operation,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var row = await operationRepository.FindCoordinationAsync(operation, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (row.ActorUserId != actor.UserId && !access.IsPlatformOperator(actor.UserId))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        return SchoolChangeMappings.Response(row);
    }

    public async Task<SchedulingDecision> DecisionAsync(Guid school, Guid operation, CancellationToken ct)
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
            row.State is "LocalApplied" or "Committed",
            row.State == "AbortPending" ? "Aborted" : row.State
        );
    }
}
