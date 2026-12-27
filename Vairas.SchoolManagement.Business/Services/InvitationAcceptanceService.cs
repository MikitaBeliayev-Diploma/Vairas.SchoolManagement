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
    /// <summary>
    /// With Scheduling connected an acceptance is a school change like any other. Without it only a member of staff
    /// who already has the membership can accept: nothing changes that Scheduling would have to know of.
    /// </summary>
    public async Task<AcceptanceDto> AcceptAsync(
        Guid school,
        Guid id,
        Guid operation,
        AcceptInvitationCommand request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(id);
        SchoolRules.Id(operation);
        SchoolRules.Revision(request.ExpectedRevision);
        if (coordination is not null && schedulingClient?.Enabled == true)
        {
            return await AcceptThroughSchedulingAsync(school, id, operation, request, actor, ct);
        }

        var fingerprint = CommandRules.Fingerprint("AcceptInvitation", id, request, actor);
        // The owner of users is asked between two transactions: no call leaves this service while it holds the
        // lock of the school.
        var (accepted, issuerUserId) = await ReadIssuerAsync(school, id, operation, fingerprint, actor, ct);
        if (accepted is not null)
        {
            return accepted;
        }

        await activity.RequireActiveAsync(issuerUserId, ct);
        return await AcceptLocallyAsync(school, id, operation, request, fingerprint, issuerUserId, actor, ct);
    }

    private async Task<AcceptanceDto> AcceptThroughSchedulingAsync(
        Guid school,
        Guid id,
        Guid operation,
        AcceptInvitationCommand request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        var result = await coordination!.ChangeAsync(
            school,
            operation,
            new(SchoolChangeKinds.AcceptInvitation, id, request.ExpectedRevision),
            actor,
            ct
        );
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var invitation = await invitationRepository.FindAsync(id, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        return new(
            operation,
            school,
            id,
            invitation.Revision,
            result.State == CoordinationStates.Committed
                ? OperationStatus.Committed
                : OperationStatus.ReconciliationPending,
            result.State,
            result.State == CoordinationStates.Committed,
            invitation.ResultMembershipId,
            invitation.ResultEnrollmentId
        );
    }

    /// <summary>The answer of an invitation that is already accepted, or the user who issued a pending one.</summary>
    private async Task<(AcceptanceDto? Accepted, Guid IssuerUserId)> ReadIssuerAsync(
        Guid school,
        Guid id,
        Guid operation,
        string fingerprint,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await admission.OpenForInvitationAsync(school, actor, write: false, ct);
        var invitation = await invitationRepository.FindOfTargetAsync(id, actor.UserId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        var prior = await operationRepository.FindAsync(operation, ct);
        if (prior is not null)
        {
            SchoolRules.Replay(prior, fingerprint, actor.UserId);
        }

        if (invitation.Status == InvitationStatus.Accepted)
        {
            return (await AcceptedAsync(invitation, ct), Guid.Empty);
        }

        SchoolRules.Pending(invitation, await unitOfWork.NowAsync(ct));
        var issued = await operationRepository.FindAsync(invitation.IssuedOperationId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        return (null, issued.ActorUserId);
    }

    /// <summary>Everything read before is read again under the lock of the school, and only then is it accepted.</summary>
    private async Task<AcceptanceDto> AcceptLocallyAsync(
        Guid school,
        Guid id,
        Guid operation,
        AcceptInvitationCommand request,
        string fingerprint,
        Guid issuerUserId,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await admission.OpenForInvitationAsync(school, actor, write: true, ct);
        var now = await unitOfWork.NowAsync(ct);
        var invitation = await invitationRepository.FindOfTargetAsync(id, actor.UserId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        var replay = await journal.FindReplayAsync(operation, fingerprint, actor, ct);
        if (invitation.Status == InvitationStatus.Accepted)
        {
            return await AcceptedAsync(invitation, ct);
        }

        if (replay is not null)
        {
            throw new ConflictException(FailureReasons.InvitationTerminal);
        }

        SchoolRules.Pending(invitation, now);
        SchoolRules.Match(request.ExpectedRevision, invitation.Revision);
        await RequireSameValidIssuerAsync(school, invitation, issuerUserId, now, ct);
        var membership = await StaffMembershipAsync(invitation, actor, now, ct);
        now = await unitOfWork.NowAsync(ct);
        SchoolRules.Pending(invitation, now);
        CommandRules.Fresh(actor, now);
        invitation.Status = InvitationStatus.Accepted;
        invitation.Revision++;
        invitation.AcceptedAt = now;
        invitation.AcceptedOperationId = operation;
        invitation.ResultMembershipId = membership.MembershipId;
        journal.Record(
            school,
            operation,
            "AcceptInvitation",
            "SchoolInvitation",
            id,
            fingerprint,
            actor,
            now,
            request.ExpectedRevision,
            invitation.Revision
        );
        var response = new AcceptanceDto(
            operation,
            school,
            id,
            invitation.Revision,
            OperationStatus.Committed,
            "Completed",
            true,
            membership.MembershipId,
            null
        );
        await journal.CommitAsync(transaction, actor, ct);
        return response;
    }

    /// <summary>The school is active and the invitation still stands on the right of the same user who issued it.</summary>
    private async Task RequireSameValidIssuerAsync(
        Guid school,
        SchoolInvitation invitation,
        Guid issuerUserId,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        if (
            await schoolRepository.FindActiveAsync(school, ct) is null
            || await admission.FindValidIssuerAsync(invitation, now, ct) is null
        )
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var issued = await operationRepository.FindAsync(invitation.IssuedOperationId, ct);
        if (issued?.ActorUserId != issuerUserId)
        {
            throw new ConflictException(FailureReasons.RevisionConflict);
        }
    }

    /// <summary>
    /// The membership the invited member of staff already has in that role. A learner, or anyone who would get a new
    /// membership, can accept only through Scheduling.
    /// </summary>
    private async Task<SchoolMembership> StaffMembershipAsync(
        SchoolInvitation invitation,
        SchoolActor actor,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        if (invitation.Role == SchoolRole.Student)
        {
            throw new ServiceUnavailableException(FailureReasons.ActivationIntegrationNotReady);
        }

        if (
            invitation.Role == SchoolRole.Teacher && actor.TeacherId is null
            || invitation.Role == SchoolRole.Administrator && actor.AdministratorId is null
        )
        {
            throw new UnprocessableEntityException(FailureReasons.OwnProfileRequired);
        }

        var memberships = await membershipRepository.ListOfUserInRoleAsync(actor.UserId, invitation.Role, ct);
        return memberships.SingleOrDefault(x => SchoolRules.Effective(x, now))
            ?? throw new ServiceUnavailableException(FailureReasons.ActivationIntegrationNotReady);
    }

    private async Task<AcceptanceDto> AcceptedAsync(SchoolInvitation invitation, CancellationToken ct)
    {
        var accepted = (
            invitation.AcceptedOperationId is Guid acceptedOperationId
                ? await operationRepository.FindAsync(acceptedOperationId, ct)
                : null
        ) ?? throw new ServiceUnavailableException(FailureReasons.AcceptanceUnverified);
        if (accepted.Status != OperationStatus.Committed)
        {
            throw new ServiceUnavailableException(FailureReasons.AcceptanceNotFinalized);
        }

        return new(
            accepted.OperationId,
            invitation.SchoolId,
            invitation.InvitationId,
            invitation.Revision,
            accepted.Status,
            "Completed",
            true,
            invitation.ResultMembershipId,
            invitation.ResultEnrollmentId
        );
    }
}
