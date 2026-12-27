namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchoolChangeCoordinator(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IOperationRepository operationRepository,
    ISchoolChangeApplier applier,
    ISchedulingTransitionBuilder transitions,
    ILearningEventWriter learningEvents,
    IUserActivity activity,
    SchoolAccessOptions access,
    ISchoolSchedulingClient scheduling,
    TimeProvider clock,
    ILearningCompletionClient? learning = null
) : ISchoolChangeCoordinator
{
    public async Task<SchoolChangeResponse> ResumeAsync(Guid school, Guid operation, CancellationToken ct)
    {
        if (!scheduling.Enabled)
        {
            throw new ServiceUnavailableException(FailureReasons.ActivationIntegrationNotReady);
        }

        SchoolCoordination initial;
        await using (var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct))
        {
            initial = await operationRepository.FindCoordinationAsync(operation, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
        }

        if (initial.State is "Committed" or "Aborted")
        {
            return SchoolChangeMappings.Response(initial);
        }

        if (initial.State == "AbortPending")
        {
            return await FinishAbortAsync(school, operation, ct);
        }

        if (initial.State == "Pending")
        {
            await activity.RequireActiveAsync(initial.ActorUserId, ct);
        }

        var command = CoordinationWire.Read<SchoolChangeRequest>(initial.CommandJson);
        if (initial.TransitionJson.Length == 0)
        {
            var transition = await transitions.BuildAsync(initial, command, ct);
            await using var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct);
            var row = (await operationRepository.FindCoordinationAsync(operation, ct))!;
            if (row.State != "Pending")
            {
                return SchoolChangeMappings.Response(row);
            }

            if (row.TransitionJson.Length == 0)
            {
                row.TransitionJson = CoordinationWire.Save(transition);
                row.PayloadHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(row.TransitionJson)));
                await transaction.CommitAsync(ct);
            }
            initial = row;
        }
        if (initial.State == "Pending")
        {
            try
            {
                var prepared = await scheduling.PrepareAsync(
                    CoordinationWire.Read<SchedulingTransition>(initial.TransitionJson),
                    ct
                );
                if (
                    prepared.OperationId != operation
                    || prepared.SchoolId != school
                    || prepared.Revision != initial.AfterRevision
                    || prepared.Status is not ("Prepared" or "Committed")
                )
                {
                    throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
                }
            }
            catch (ConflictException)
            {
                await using var rejected = await unitOfWork.BeginTransactionAsync(school, true, ct);
                var rejectedRow = (await operationRepository.FindCoordinationAsync(operation, ct))!;
                if (rejectedRow.State == "Pending")
                {
                    rejectedRow.State = "Aborted";
                    var op = (await operationRepository.FindAsync(operation, ct))!;
                    op.Status = OperationStatus.Rejected;
                    op.ResolvedAt = await unitOfWork.NowAsync(ct);
                    op.OutcomeCode = "SCHEDULING_REJECTED";
                    await rejected.CommitAsync(ct);
                }
                throw;
            }
            // A prepared barrier remains until authoritative local apply/abort is resolved, even if this process stops here.
            LearningCompletionEvidence? completionEvidence = null;
            if (command.Kind == "EndEnrollment" && command.Status == "Completed")
            {
                if (learning is null)
                {
                    throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
                }

                completionEvidence = await learning.RequireCurrentCompletionAsync(school, command.TargetId, ct);
            }
            await using var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct);
            var row = (await operationRepository.FindCoordinationAsync(operation, ct))!;
            if (row.State == "Pending")
            {
                var schoolRow = (await schoolRepository.FindAsync(school, ct))!;
                if (schoolRow.Revision != row.BeforeRevision)
                {
                    throw new ConflictException(FailureReasons.RevisionConflict);
                }

                if (completionEvidence is not null && completionEvidence.ValidUntil <= clock.GetUtcNow())
                {
                    throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
                }

                await applier.ApplyAsync(row, command, ct, completionEvidence);
                schoolRow.Revision = row.AfterRevision;
                schoolRow.UpdatedAt = clock.GetUtcNow();
                row.State = "LocalApplied";
                await learningEvents.QueueAsync(row, command, ct);
                var op = (await operationRepository.FindAsync(operation, ct))!;
                op.Status = OperationStatus.ReconciliationPending;
                op.ResultingSchoolRevision = row.AfterRevision;
                await transaction.CommitAsync(ct);
            }
        }
        await using (var current = await unitOfWork.BeginTransactionAsync(school, false, ct))
        {
            var state = (await operationRepository.FindCoordinationAsync(operation, ct))!.State;
            if (state == "AbortPending")
            {
                return await FinishAbortAsync(school, operation, ct);
            }

            if (state == "Aborted")
            {
                return SchoolChangeMappings.Response((await operationRepository.FindCoordinationAsync(operation, ct))!);
            }
        }
        var finished = await scheduling.FinishAsync(school, operation, "commit", ct);
        if (
            finished.OperationId != operation
            || finished.SchoolId != school
            || finished.Status != "Committed"
            || finished.Revision != initial.AfterRevision
        )
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        await using (var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct))
        {
            var row = (await operationRepository.FindCoordinationAsync(operation, ct))!;
            if (row.State == "LocalApplied")
            {
                row.State = "Committed";
                var op = (await operationRepository.FindAsync(operation, ct))!;
                op.Status = OperationStatus.Committed;
                op.ResolvedAt = await unitOfWork.NowAsync(ct);
                op.OutcomeCode = "COMMITTED";
                await transaction.CommitAsync(ct);
            }
            return SchoolChangeMappings.Response(row);
        }
    }

    public async Task<SchoolChangeResponse> AbortAsync(
        Guid school,
        Guid operation,
        string reason,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        SchoolRules.Text(reason, 500);
        if (!access.IsPlatformOperator(actor.UserId))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        await activity.RequireActiveAsync(actor.UserId, ct);
        await using (var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct))
        {
            var row = await operationRepository.FindCoordinationAsync(operation, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            if (row.State is "LocalApplied" or "Committed")
            {
                throw new ConflictException(FailureReasons.LocalCommitCannotAbort);
            }

            if (row.State == "Aborted")
            {
                return SchoolChangeMappings.Response(row);
            }

            if (row.State == "Pending")
            {
                var op = (await operationRepository.FindAsync(operation, ct))!;
                var now = clock.GetUtcNow();
                operationRepository.Add(
                    new SchoolOperation
                    {
                        OperationId = Guid.NewGuid(),
                        SchoolId = school,
                        CommandName = "AbortCoordination",
                        TargetKind = "ActivationOperation",
                        TargetId = operation,
                        ActorUserId = actor.UserId,
                        Channel = OperationChannel.Web,
                        Status = OperationStatus.Committed,
                        RequestFingerprint = SchoolRules.Fingerprint(
                            "AbortCoordination",
                            operation,
                            new { reason },
                            actor
                        ),
                        RequestedAt = now,
                        ResolvedAt = now,
                        Reason = reason,
                        AuthorityBasis = "configured platform operator",
                        OutcomeCode = "ABORT_REQUESTED",
                    }
                );
                if (row.TransitionJson.Length == 0)
                {
                    row.State = "Aborted";
                    op.Status = OperationStatus.Rejected;
                    op.ResolvedAt = await unitOfWork.NowAsync(ct);
                    op.OutcomeCode = "OPERATOR_ABORTED";
                    await transaction.CommitAsync(ct);
                    return SchoolChangeMappings.Response(row);
                }
                row.State = "AbortPending";
                op.Status = OperationStatus.ReconciliationPending;
                op.OutcomeCode = "OPERATOR_ABORT_REQUESTED";
                await transaction.CommitAsync(ct);
            }
        }
        return await FinishAbortAsync(school, operation, ct);
    }

    private async Task<SchoolChangeResponse> FinishAbortAsync(Guid school, Guid operation, CancellationToken ct)
    {
        var result = await scheduling.FinishAsync(school, operation, "abort", ct);
        if (result.SchoolId != school || result.OperationId != operation || result.Status != "Aborted")
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct);
        var row = (await operationRepository.FindCoordinationAsync(operation, ct))!;
        if (row.State == "AbortPending")
        {
            row.State = "Aborted";
            var op = (await operationRepository.FindAsync(operation, ct))!;
            op.Status = OperationStatus.Rejected;
            op.ResolvedAt = await unitOfWork.NowAsync(ct);
            op.OutcomeCode = "OPERATOR_ABORTED";
            await transaction.CommitAsync(ct);
        }
        return SchoolChangeMappings.Response(row);
    }
}
