namespace Vairas.SchoolManagement.Business.Services;

public sealed class InvitationAcceptanceService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IInvitationRepository invitationRepository,
    IOperationRepository operationRepository,
    ISchoolAdmission admission,
    IOperationJournal journal,
    IUserActivity activity,
    ISchoolChangeService? coordination = null,
    ISchoolSchedulingClient? schedulingClient = null
) : IInvitationAcceptanceService
{
    private async Task<bool> IssuerValid(SchoolInvitation i, DateTimeOffset now, CancellationToken ct) =>
        await admission.ValidIssuerAsync(i, now, ct) is not null;

    public async Task<AcceptanceResponse> AcceptAsync(
        Guid school,
        Guid id,
        Guid operation,
        AcceptInvitationRequest request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(id);
        SchoolRules.Id(operation);
        SchoolRules.Revision(request.ExpectedRevision);
        if (coordination is not null && schedulingClient?.Enabled == true)
        {
            var result = await coordination.ChangeAsync(
                school,
                operation,
                new("AcceptInvitation", id, request.ExpectedRevision),
                actor,
                ct
            );
            await using var completed = await unitOfWork.BeginTransactionAsync(school, false, ct);
            var invitation = await invitationRepository.FindAsync(id, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            return new(
                operation,
                school,
                id,
                invitation.Revision,
                result.State == "Committed" ? OperationStatus.Committed : OperationStatus.ReconciliationPending,
                result.State,
                result.State == "Committed",
                invitation.ResultMembershipId,
                invitation.ResultEnrollmentId
            );
        }
        var fingerprint = SchoolRules.Fingerprint("AcceptInvitation", id, request, actor);
        Guid issuer;
        // External activity calls must not be made while holding School write locks.
        await using (var read = await admission.InvitationScope(school, actor, false, ct))
        {
            var invitation = await invitationRepository.FindOfTargetAsync(id, actor.UserId, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            var prior = await operationRepository.FindAsync(operation, ct);
            if (prior is not null)
            {
                SchoolRules.Replay(prior, fingerprint, actor.UserId);
            }

            if (invitation.Status == InvitationStatus.Accepted)
            {
                return await Accepted(invitation, ct);
            }

            SchoolRules.Pending(invitation, await unitOfWork.NowAsync(ct));
            var issued = await operationRepository.FindAsync(invitation.IssuedOperationId, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            issuer = issued.ActorUserId;
        }
        await activity.RequireActiveAsync(issuer, ct);
        await using var transaction = await admission.InvitationScope(school, actor, true, ct);
        var now = await unitOfWork.NowAsync(ct);
        var i = await invitationRepository.FindOfTargetAsync(id, actor.UserId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        var existing = await journal.Replay(school, operation, fingerprint, actor, ct);
        if (i.Status == InvitationStatus.Accepted)
        {
            return await Accepted(i, ct);
        }

        if (existing is not null)
        {
            throw new ConflictException(FailureReasons.InvitationTerminal);
        }

        SchoolRules.Pending(i, now);
        SchoolRules.Match(request.ExpectedRevision, i.Revision);
        if (await schoolRepository.FindActiveAsync(school, ct) is null || !await IssuerValid(i, now, ct))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var issuedAgain = await operationRepository.FindAsync(i.IssuedOperationId, ct);
        if (issuedAgain?.ActorUserId != issuer)
        {
            throw new ConflictException(FailureReasons.RevisionConflict);
        }

        if (i.Role == SchoolRole.Student)
        {
            throw new ServiceUnavailableException(FailureReasons.ActivationIntegrationNotReady);
        }

        if (
            i.Role == SchoolRole.Teacher && actor.TeacherId is null
            || i.Role == SchoolRole.Administrator && actor.AdministratorId is null
        )
        {
            throw new UnprocessableEntityException(FailureReasons.OwnProfileRequired);
        }

        var matching = (await membershipRepository.ListOfUserInRoleAsync(actor.UserId, i.Role, ct)).SingleOrDefault(x =>
            SchoolRules.Effective(x, now)
        );
        if (matching is null)
        {
            throw new ServiceUnavailableException(FailureReasons.ActivationIntegrationNotReady);
        }
        // Only unchanged effective staff reuse is a local-only acceptance.
        now = await unitOfWork.NowAsync(ct);
        SchoolRules.Pending(i, now);
        SchoolRules.Fresh(actor, now);
        i.Status = InvitationStatus.Accepted;
        i.Revision++;
        i.AcceptedAt = now;
        i.AcceptedOperationId = operation;
        i.ResultMembershipId = matching.MembershipId;
        operationRepository.Add(
            journal.Operation(
                school,
                operation,
                "AcceptInvitation",
                "SchoolInvitation",
                id,
                fingerprint,
                actor,
                now,
                request.ExpectedRevision,
                i.Revision
            )
        );
        var response = new AcceptanceResponse(
            operation,
            school,
            id,
            i.Revision,
            OperationStatus.Committed,
            "Completed",
            true,
            matching.MembershipId,
            null
        );
        await journal.Finalize(transaction, actor, ct);
        return response;
    }

    private async Task<AcceptanceResponse> Accepted(SchoolInvitation i, CancellationToken ct)
    {
        var op = (
            i.AcceptedOperationId is Guid acceptedOperation
                ? await operationRepository.FindAsync(acceptedOperation, ct)
                : null
        ) ?? throw new ServiceUnavailableException(FailureReasons.AcceptanceUnverified);
        if (op.Status != OperationStatus.Committed)
        {
            throw new ServiceUnavailableException(FailureReasons.AcceptanceNotFinalized);
        }

        return new(
            op.OperationId,
            i.SchoolId,
            i.InvitationId,
            i.Revision,
            op.Status,
            "Completed",
            true,
            i.ResultMembershipId,
            i.ResultEnrollmentId
        );
    }
}
