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
    /// <summary>
    /// Carries a recorded change as far as it can go: describes it to Scheduling, has Scheduling prepare it, applies
    /// it here and tells Scheduling to commit. Each step is saved on its own, so a call that stopped half-way is
    /// continued by the next one from where it stopped. Scheduling is never called inside a transaction.
    /// </summary>
    public async Task<SchoolChangeDto> ResumeAsync(Guid school, Guid operation, CancellationToken ct)
    {
        if (!scheduling.Enabled)
        {
            throw new ServiceUnavailableException(FailureReasons.ActivationIntegrationNotReady);
        }

        var coordination = await ReadAsync(school, operation, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (coordination.State is CoordinationStates.Committed or CoordinationStates.Aborted)
        {
            return coordination.ToDto();
        }

        if (coordination.State == CoordinationStates.AbortPending)
        {
            return await FinishAbortAsync(school, operation, ct);
        }

        if (coordination.State == CoordinationStates.Pending)
        {
            await activity.RequireActiveAsync(coordination.ActorUserId, ct);
        }

        var command = CoordinationWire.Read<SchoolChangeCommand>(coordination.CommandJson);
        if (coordination.TransitionJson.Length == 0)
        {
            coordination = await SaveTransitionAsync(coordination, command, ct);
            if (coordination.State != CoordinationStates.Pending)
            {
                return coordination.ToDto();
            }
        }

        if (coordination.State == CoordinationStates.Pending)
        {
            await PrepareInSchedulingAsync(coordination, ct);
            // What Scheduling prepared stays in its way until the change is applied or aborted here, even if this
            // process stops now.
            var completionEvidence = await CompletionEvidenceAsync(school, command, ct);
            await ApplyAsync(coordination, command, completionEvidence, ct);
        }

        // The platform operator may have aborted the change in the meantime.
        var current = (await ReadAsync(school, operation, ct))!;
        if (current.State == CoordinationStates.AbortPending)
        {
            return await FinishAbortAsync(school, operation, ct);
        }

        if (current.State == CoordinationStates.Aborted)
        {
            return current.ToDto();
        }

        var finished = await scheduling.FinishAsync(school, operation, "commit", ct);
        if (
            finished.OperationId != operation
            || finished.SchoolId != school
            || finished.Status != SchedulingTransitionStatuses.Committed
            || finished.Revision != coordination.AfterRevision
        )
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        return await MarkCommittedAsync(school, operation, ct);
    }

    /// <summary>
    /// The platform operator gives up a change that is not applied yet. A change Scheduling has not heard of ends
    /// here; otherwise Scheduling releases what it prepared first.
    /// </summary>
    public async Task<SchoolChangeDto> AbortAsync(
        Guid school,
        Guid operation,
        string reason,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        CommandRules.Fresh(actor, clock.GetUtcNow());
        SchoolRules.Text(reason, 500);
        if (!access.IsPlatformOperator(actor.UserId))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        await activity.RequireActiveAsync(actor.UserId, ct);
        var ended = await RequestAbortAsync(school, operation, reason, actor, ct);
        return ended ?? await FinishAbortAsync(school, operation, ct);
    }

    private async Task<SchoolCoordination?> ReadAsync(Guid school, Guid operation, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        return await operationRepository.FindCoordinationAsync(operation, ct);
    }

    /// <summary>
    /// The transition is built once and saved with its hash: Scheduling is always shown the same one, however many
    /// times the change is resumed.
    /// </summary>
    private async Task<SchoolCoordination> SaveTransitionAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand command,
        CancellationToken ct
    )
    {
        var transition = await transitions.BuildAsync(coordination, command, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(coordination.SchoolId, true, ct);
        var row = (await operationRepository.FindCoordinationAsync(coordination.OperationId, ct))!;
        if (row.State == CoordinationStates.Pending && row.TransitionJson.Length == 0)
        {
            row.TransitionJson = CoordinationWire.Save(transition);
            row.PayloadHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(row.TransitionJson)));
            await transaction.CommitAsync(ct);
        }

        return row;
    }

    /// <summary>A refusal of Scheduling ends the change; any other failure leaves it pending to be tried again.</summary>
    private async Task PrepareInSchedulingAsync(SchoolCoordination coordination, CancellationToken ct)
    {
        try
        {
            var prepared = await scheduling.PrepareAsync(
                CoordinationWire.Read<SchedulingTransition>(coordination.TransitionJson),
                ct
            );
            if (
                prepared.OperationId != coordination.OperationId
                || prepared.SchoolId != coordination.SchoolId
                || prepared.Revision != coordination.AfterRevision
                || prepared.Status
                    is not (SchedulingTransitionStatuses.Prepared or SchedulingTransitionStatuses.Committed)
            )
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }
        }
        catch (ConflictException)
        {
            await RejectAsync(coordination, ct);
            throw;
        }
    }

    private async Task RejectAsync(SchoolCoordination coordination, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(coordination.SchoolId, true, ct);
        var row = (await operationRepository.FindCoordinationAsync(coordination.OperationId, ct))!;
        if (row.State != CoordinationStates.Pending)
        {
            return;
        }

        row.State = CoordinationStates.Aborted;
        var journalEntry = (await operationRepository.FindAsync(coordination.OperationId, ct))!;
        journalEntry.Status = OperationStatus.Rejected;
        journalEntry.ResolvedAt = await unitOfWork.NowAsync(ct);
        journalEntry.OutcomeCode = "SCHEDULING_REJECTED";
        await transaction.CommitAsync(ct);
    }

    /// <summary>Only a completed enrollment needs evidence: what LearningTracking confirms right now.</summary>
    private async Task<LearningCompletionEvidence?> CompletionEvidenceAsync(
        Guid school,
        SchoolChangeCommand command,
        CancellationToken ct
    )
    {
        if (command.Kind != SchoolChangeKinds.EndEnrollment || command.Status != "Completed")
        {
            return null;
        }

        if (learning is null)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        return await learning.RequireCurrentCompletionAsync(school, command.TargetId, ct);
    }

    /// <summary>
    /// Applies the change if the school is still at the revision the change was recorded against, moves the school
    /// to the next revision and queues the events for LearningTracking — all in one transaction.
    /// </summary>
    private async Task ApplyAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand command,
        LearningCompletionEvidence? completionEvidence,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(coordination.SchoolId, true, ct);
        var row = (await operationRepository.FindCoordinationAsync(coordination.OperationId, ct))!;
        if (row.State != CoordinationStates.Pending)
        {
            return;
        }

        var school = (await schoolRepository.FindAsync(coordination.SchoolId, ct))!;
        if (school.Revision != row.BeforeRevision)
        {
            throw new ConflictException(FailureReasons.RevisionConflict);
        }

        if (completionEvidence is not null && completionEvidence.ValidUntil <= clock.GetUtcNow())
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        await applier.ApplyAsync(row, command, completionEvidence, ct);
        school.Revision = row.AfterRevision;
        school.UpdatedAt = clock.GetUtcNow();
        row.State = CoordinationStates.LocalApplied;
        await learningEvents.QueueAsync(row, command, ct);
        var journalEntry = (await operationRepository.FindAsync(coordination.OperationId, ct))!;
        journalEntry.Status = OperationStatus.ReconciliationPending;
        journalEntry.ResultingSchoolRevision = row.AfterRevision;
        await transaction.CommitAsync(ct);
    }

    private async Task<SchoolChangeDto> MarkCommittedAsync(Guid school, Guid operation, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct);
        var row = (await operationRepository.FindCoordinationAsync(operation, ct))!;
        if (row.State == CoordinationStates.LocalApplied)
        {
            row.State = CoordinationStates.Committed;
            var journalEntry = (await operationRepository.FindAsync(operation, ct))!;
            journalEntry.Status = OperationStatus.Committed;
            journalEntry.ResolvedAt = await unitOfWork.NowAsync(ct);
            journalEntry.OutcomeCode = "COMMITTED";
            await transaction.CommitAsync(ct);
        }

        return row.ToDto();
    }

    /// <summary>
    /// The answer when the change is over without Scheduling, or nothing when Scheduling still has to release what
    /// it prepared. A change that is applied here can no longer be aborted.
    /// </summary>
    private async Task<SchoolChangeDto?> RequestAbortAsync(
        Guid school,
        Guid operation,
        string reason,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct);
        var row = await operationRepository.FindCoordinationAsync(operation, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (row.State is CoordinationStates.LocalApplied or CoordinationStates.Committed)
        {
            throw new ConflictException(FailureReasons.LocalCommitCannotAbort);
        }

        if (row.State == CoordinationStates.Aborted)
        {
            return row.ToDto();
        }

        if (row.State != CoordinationStates.Pending)
        {
            return null;
        }

        var journalEntry = (await operationRepository.FindAsync(operation, ct))!;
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
                RequestFingerprint = CommandRules.Fingerprint("AbortCoordination", operation, new { reason }, actor),
                RequestedAt = now,
                ResolvedAt = now,
                Reason = reason,
                AuthorityBasis = "configured platform operator",
                OutcomeCode = "ABORT_REQUESTED",
            }
        );
        if (row.TransitionJson.Length == 0)
        {
            row.State = CoordinationStates.Aborted;
            journalEntry.Status = OperationStatus.Rejected;
            journalEntry.ResolvedAt = await unitOfWork.NowAsync(ct);
            journalEntry.OutcomeCode = "OPERATOR_ABORTED";
            await transaction.CommitAsync(ct);
            return row.ToDto();
        }

        row.State = CoordinationStates.AbortPending;
        journalEntry.Status = OperationStatus.ReconciliationPending;
        journalEntry.OutcomeCode = "OPERATOR_ABORT_REQUESTED";
        await transaction.CommitAsync(ct);
        return null;
    }

    private async Task<SchoolChangeDto> FinishAbortAsync(Guid school, Guid operation, CancellationToken ct)
    {
        var result = await scheduling.FinishAsync(school, operation, "abort", ct);
        if (
            result.SchoolId != school
            || result.OperationId != operation
            || result.Status != SchedulingTransitionStatuses.Aborted
        )
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct);
        var row = (await operationRepository.FindCoordinationAsync(operation, ct))!;
        if (row.State == CoordinationStates.AbortPending)
        {
            row.State = CoordinationStates.Aborted;
            var journalEntry = (await operationRepository.FindAsync(operation, ct))!;
            journalEntry.Status = OperationStatus.Rejected;
            journalEntry.ResolvedAt = await unitOfWork.NowAsync(ct);
            journalEntry.OutcomeCode = "OPERATOR_ABORTED";
            await transaction.CommitAsync(ct);
        }

        return row.ToDto();
    }
}
