namespace Vairas.SchoolManagement.Business.Services;

public sealed class InvitationService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IInvitationRepository invitationRepository,
    IOperationRepository operationRepository,
    ISchoolAdmission admission,
    IOperationJournal journal,
    SchoolAccessOptions access,
    TimeProvider clock
) : IInvitationService
{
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
    ) =>
        access.IsPlatformOperator(actor)
        || role != SchoolRole.Administrator && await admission.Admin(school, actor, now, ct) is not null;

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
        await using var transaction = await admission.Open(school, actor, false, true, ct);
        var now = await unitOfWork.NowAsync(ct);
        if (!await CanIssue(school, request.Role, actor.UserId, now, ct))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var prior = await journal.Replay(school, operation, fingerprint, actor, ct);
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

        var admin = access.IsPlatformOperator(actor.UserId)
            ? null
            : await admission.Admin(school, actor.UserId, now, ct);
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
            journal.Operation(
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
        await journal.Finalize(transaction, actor, ct);
        return new(operation, response, false);
    }

    public async Task<InvitationResponse> InvitationAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Id(id);
        await using var transaction = await admission.InvitationScope(school, actor, false, ct);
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

        await using var transaction = await admission.Open(school, actor, true, false, ct);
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
            await using var transaction = await admission.InvitationScope(sid, actor, false, ct);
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
        await using var transaction = await admission.InvitationScope(school, actor, true, ct);
        var i = await invitationRepository.FindAsync(id, ct) ?? throw new NotFoundException(FailureReasons.NotFound);
        if (!await CanIssue(school, i.Role, actor.UserId, await unitOfWork.NowAsync(ct), ct))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        var prior = await journal.Replay(school, operation, fingerprint, actor, ct);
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
        var op = journal.Operation(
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
        await journal.Finalize(transaction, actor, ct);
        return new(operation, response, false);
    }
}
