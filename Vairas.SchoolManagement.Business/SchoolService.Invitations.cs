namespace Vairas.SchoolManagement.Business;

public sealed partial class SchoolService
{
    private async Task<IUnitOfWorkTransaction> InvitationScope(
        Guid school,
        SchoolActor actor,
        bool write,
        CancellationToken ct
    )
    {
        SchoolRules.Id(school);
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        var transaction = await unitOfWork.BeginTransactionAsync(school, write, ct);
        try
        {
            SchoolRules.Fresh(actor, await unitOfWork.NowAsync(ct));
            if (write && await HasPendingCoordinationAsync(school, ct))
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }
            // Invitation access is authorized against the exact target or issuer below.
            // A self-only list must not reveal whether its school filter exists.
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private async Task<bool> IssuerValid(SchoolInvitation i, DateTimeOffset now, CancellationToken ct) =>
        await ValidIssuerAsync(i, now, ct) is not null;

    private async Task<Guid?> ValidIssuerAsync(SchoolInvitation i, DateTimeOffset now, CancellationToken ct)
    {
        var operation = await operationRepository.FindAsync(i.IssuedOperationId, ct);
        if (operation is null || operation.ActorUserId == Guid.Empty)
        {
            return null;
        }

        if (i.IssuerMembershipId is Guid membership)
        {
            var m = await membershipRepository.FindAsync(membership, ct);
            return
                i.Role != SchoolRole.Administrator
                && m is not null
                && m.UserId == operation.ActorUserId
                && m.Role == SchoolRole.Administrator
                && SchoolRules.Effective(m, now)
                ? operation.ActorUserId
                : null;
        }
        return Operator(operation.ActorUserId) ? operation.ActorUserId : null;
    }

    private async Task<InvitationResponse> InvitationDto(SchoolInvitation i, CancellationToken ct)
    {
        OperationStatus? status = null;
        if (i.AcceptedOperationId is Guid operation)
        {
            status = (await operationRepository.FindAsync(operation, ct))?.Status;
        }

        return SchoolRules.Invitation(i, status, await unitOfWork.NowAsync(ct));
    }

    private async Task<bool> CanIssue(
        Guid school,
        SchoolRole role,
        Guid actor,
        DateTimeOffset now,
        CancellationToken ct
    ) => Operator(actor) || role != SchoolRole.Administrator && await Admin(school, actor, now, ct) is not null;

    public async Task<MutationResponse<InvitationResponse>> IssueAsync(
        Guid school,
        Guid operation,
        IssueInvitationRequest request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(operation);
        SchoolRules.Issue(request);
        request = request with { CategoryCode = SchoolRules.Optional(request.CategoryCode, 20) };
        var fingerprint = SchoolRules.Fingerprint("IssueInvitation", null, request, actor);
        await using var transaction = await Open(school, actor, false, true, ct);
        var now = await unitOfWork.NowAsync(ct);
        if (!await CanIssue(school, request.Role, actor.UserId, now, ct))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var prior = await Replay(school, operation, fingerprint, actor, ct);
        if (prior is not null)
        {
            return new(
                operation,
                await InvitationDto(
                    await invitationRepository.FindAsync(prior.TargetId, ct)
                        ?? throw new NotFoundException(FailureReasons.NotFound),
                    ct
                ),
                true
            );
        }

        var admin = Operator(actor.UserId) ? null : await Admin(school, actor.UserId, now, ct);
        var invitation = new SchoolInvitation
        {
            InvitationId = Guid.NewGuid(),
            SchoolId = school,
            TargetUserId = request.TargetUserId,
            Role = request.Role,
            CategoryCode = request.CategoryCode,
            IssuerMembershipId = admin?.MembershipId,
            Status = InvitationStatus.Pending,
            Revision = 1,
            CreatedAt = now,
            ExpiresAt = now.AddHours(24),
            IssuedOperationId = operation,
        };
        operationRepository.Add(
            Operation(
                school,
                operation,
                "IssueInvitation",
                "SchoolInvitation",
                invitation.InvitationId,
                fingerprint,
                actor,
                now,
                null,
                1
            )
        );
        invitationRepository.Add(invitation);
        var response = SchoolRules.Invitation(invitation, null, now);
        await Finalize(transaction, actor, ct);
        return new(operation, response, false);
    }

    public async Task<InvitationResponse> InvitationAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Id(id);
        await using var transaction = await InvitationScope(school, actor, false, ct);
        var i = await invitationRepository.FindAsync(id, ct) ?? throw new NotFoundException(FailureReasons.NotFound);
        if (
            i.TargetUserId != actor.UserId
            && !await CanIssue(school, i.Role, actor.UserId, await unitOfWork.NowAsync(ct), ct)
        )
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        return await InvitationDto(i, ct);
    }

    public async Task<InvitationListResponse> SchoolInvitationsAsync(
        Guid school,
        int limit,
        string? cursor,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        if (limit is < 1 or > 100)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        await using var transaction = await Open(school, actor, true, false, ct);
        InvitationCursor? after = null;
        if (cursor is not null)
        {
            try
            {
                if (cursor.Length > 512)
                {
                    throw new BadRequestException(FailureReasons.ValidationFailed);
                }

                after = JsonSerializer.Deserialize<InvitationCursor>(Convert.FromBase64String(cursor))
                    ?? throw new BadRequestException(FailureReasons.ValidationFailed);
                if (after.School != school)
                {
                    throw new BadRequestException(FailureReasons.ValidationFailed);
                }

                SchoolRules.Id(after.Id);
            }
            catch (Exception e) when (e is FormatException or JsonException)
            {
                throw new BadRequestException(FailureReasons.ValidationFailed);
            }
        }
        var rows = await invitationRepository.ListPageAsync(limit + 1, after, ct);
        var items = new List<InvitationResponse>();
        foreach (var row in rows.Take(limit))
        {
            items.Add(await InvitationDto(row, ct));
        }

        var last = items.LastOrDefault();
        var next =
            rows.Count > limit && last is not null
                ? Convert.ToBase64String(
                    JsonSerializer.SerializeToUtf8Bytes(new InvitationCursor(last.CreatedAt, school, last.InvitationId))
                )
                : null;
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        return new(items, next, await unitOfWork.NowAsync(ct));
    }

    public async Task<InvitationListResponse> MyInvitationsAsync(
        Guid? school,
        int limit,
        string? cursor,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        if (limit is < 1 or > 100)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        if (school.HasValue)
        {
            SchoolRules.Id(school.Value);
        }

        InvitationCursor? after = null;
        if (cursor is not null)
        {
            try
            {
                if (cursor.Length > 512)
                {
                    throw new BadRequestException(FailureReasons.ValidationFailed);
                }

                after = JsonSerializer.Deserialize<InvitationCursor>(Convert.FromBase64String(cursor))
                    ?? throw new BadRequestException(FailureReasons.ValidationFailed);
                SchoolRules.Id(after.School);
                SchoolRules.Id(after.Id);
            }
            catch (Exception e) when (e is FormatException or JsonException)
            {
                throw new BadRequestException(FailureReasons.ValidationFailed);
            }
        }
        var result = new List<InvitationResponse>();
        var schools = school.HasValue
            ? new[] { school.Value }
            : await schoolRepository.ListIdsOfUserAsync(actor.UserId, actor.StudentId, ct);
        foreach (var sid in schools)
        {
            await using var transaction = await InvitationScope(sid, actor, false, ct);
            // Each scoped query returns at most one page plus a sentinel. No school can
            // contribute a later row to the global page before its own first limit+1 rows.
            var invitations = await invitationRepository.ListPageOfTargetAsync(actor.UserId, limit + 1, after, ct);
            var acceptedIds = invitations
                .Where(x => x.AcceptedOperationId.HasValue)
                .Select(x => x.AcceptedOperationId!.Value)
                .ToArray();
            var outcomes =
                acceptedIds.Length == 0
                    ? new Dictionary<Guid, OperationStatus>()
                    : (await operationRepository.ListByIdsAsync(acceptedIds, ct)).ToDictionary(
                        x => x.OperationId,
                        x => x.Status
                    );
            var now = await unitOfWork.NowAsync(ct);
            result.AddRange(
                invitations.Select(i =>
                    SchoolRules.Invitation(
                        i,
                        i.AcceptedOperationId is Guid accepted && outcomes.TryGetValue(accepted, out var status)
                            ? status
                            : null,
                        now
                    )
                )
            );
        }
        var ordered = result
            .OrderBy(x => x.CreatedAt)
            .ThenBy(x => x.SchoolId)
            .ThenBy(x => x.InvitationId)
            .Take(limit + 1)
            .ToArray();
        var items = ordered.Take(limit).ToArray();
        var last = items.LastOrDefault();
        var next =
            ordered.Length > limit && last is not null
                ? Convert.ToBase64String(
                    JsonSerializer.SerializeToUtf8Bytes(
                        new InvitationCursor(last.CreatedAt, last.SchoolId, last.InvitationId)
                    )
                )
                : null;
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        return new(items, next, clock.GetUtcNow());
    }

    public async Task<MutationResponse<InvitationResponse>> RevokeAsync(
        Guid school,
        Guid id,
        Guid operation,
        RevokeInvitationRequest request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(id);
        SchoolRules.Id(operation);
        SchoolRules.Revision(request.ExpectedRevision);
        request = request with { Reason = SchoolRules.Text(request.Reason, 500) };
        var fingerprint = SchoolRules.Fingerprint("RevokeInvitation", id, request, actor);
        await using var transaction = await InvitationScope(school, actor, true, ct);
        var i = await invitationRepository.FindAsync(id, ct) ?? throw new NotFoundException(FailureReasons.NotFound);
        if (!await CanIssue(school, i.Role, actor.UserId, await unitOfWork.NowAsync(ct), ct))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        var prior = await Replay(school, operation, fingerprint, actor, ct);
        if (prior is not null)
        {
            return new(operation, await InvitationDto(i, ct), true);
        }

        SchoolRules.Match(request.ExpectedRevision, i.Revision);
        if (i.Status != InvitationStatus.Pending)
        {
            throw new ConflictException(FailureReasons.InvitationTerminal);
        }

        var now = await unitOfWork.NowAsync(ct);
        i.Status = InvitationStatus.Revoked;
        i.Revision++;
        i.RevokedAt = now;
        i.RevokedOperationId = operation;
        var op = Operation(
            school,
            operation,
            "RevokeInvitation",
            "SchoolInvitation",
            id,
            fingerprint,
            actor,
            now,
            request.ExpectedRevision,
            i.Revision
        );
        op.Reason = request.Reason;
        operationRepository.Add(op);
        var response = SchoolRules.Invitation(i, null, now);
        await Finalize(transaction, actor, ct);
        return new(operation, response, false);
    }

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
        await using (var read = await InvitationScope(school, actor, false, ct))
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
        await using var transaction = await InvitationScope(school, actor, true, ct);
        var now = await unitOfWork.NowAsync(ct);
        var i = await invitationRepository.FindOfTargetAsync(id, actor.UserId, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        var existing = await Replay(school, operation, fingerprint, actor, ct);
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
            Operation(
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
        await Finalize(transaction, actor, ct);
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

    public async Task<SchoolAuthorityResponse> ProvisioningAsync(SchoolAuthorityRequest r, CancellationToken ct)
    {
        SchoolRules.Id(r.SchoolId);
        SchoolRules.Id(r.ActorUserId);
        SchoolRules.Id(r.TargetUserId);
        if (r.Role is not (SchoolRole.Teacher or SchoolRole.Administrator))
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        if (r.InvitationId.HasValue)
        {
            SchoolRules.Id(r.InvitationId.Value);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(r.SchoolId, false, ct);
        var now = await unitOfWork.NowAsync(ct);
        var active = await schoolRepository.FindActiveAsync(r.SchoolId, ct) is not null;
        var allowed = false;
        Guid? issuerUserId = null;
        var basis = "denied";
        var until = now.AddSeconds(15);
        if (
            active
            && r.Bootstrap
            && r.Role == SchoolRole.Administrator
            && r.InvitationId is null
            && Operator(r.ActorUserId)
        )
        {
            allowed = !(await membershipRepository.ListInRoleAsync(SchoolRole.Administrator, ct)).Any(x =>
                SchoolRules.Effective(x, now)
            );
            if (allowed)
            {
                basis = "configured-operator:first-administrator";
                issuerUserId = r.ActorUserId;
            }
        }
        else if (active && !r.Bootstrap && r.ActorUserId == r.TargetUserId && r.InvitationId is Guid invitationId)
        {
            var i = await invitationRepository.FindOfTargetInRoleAsync(invitationId, r.TargetUserId, r.Role, ct);
            if (
                i is not null
                && (i.Status == InvitationStatus.Accepted || i.Status == InvitationStatus.Pending && i.ExpiresAt > now)
                && await ValidIssuerAsync(i, now, ct) is Guid issuer
            )
            {
                allowed = true;
                issuerUserId = issuer;
                basis = $"invitation:{i.InvitationId:D}:revision:{i.Revision}";
                if (i.Status == InvitationStatus.Pending && i.ExpiresAt < until)
                {
                    until = i.ExpiresAt;
                }
            }
        }
        return new(
            allowed,
            r.ActorUserId,
            r.TargetUserId,
            r.SchoolId,
            r.InvitationId,
            r.Role,
            r.Bootstrap,
            basis,
            until,
            issuerUserId
        );
    }
}
