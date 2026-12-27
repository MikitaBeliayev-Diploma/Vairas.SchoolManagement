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
    private async Task<InvitationResponse> ToResponseAsync(SchoolInvitation i, CancellationToken ct)
    {
        OperationStatus? status = null;
        if (i.AcceptedOperationId is Guid operation)
        {
            status = (await operationRepository.FindAsync(operation, ct))?.Status;
        }

        return SchoolRules.Invitation(i, status, await unitOfWork.NowAsync(ct));
    }

    private async Task<bool> CanIssueAsync(SchoolRole role, Guid actor, DateTimeOffset now, CancellationToken ct) =>
        access.IsPlatformOperator(actor)
        || role != SchoolRole.Administrator && await admission.FindAdministratorAsync(actor, now, ct) is not null;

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
        await using var transaction = await admission.OpenAsync(school, actor, administrator: false, write: true, ct);
        var now = await unitOfWork.NowAsync(ct);
        if (!await CanIssueAsync(request.Role, actor.UserId, now, ct))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var prior = await journal.FindReplayAsync(operation, fingerprint, actor, ct);
        if (prior is not null)
        {
            return new(
                operation,
                await ToResponseAsync(
                    await invitationRepository.FindAsync(prior.TargetId, ct)
                        ?? throw new NotFoundException(FailureReasons.NotFound),
                    ct
                ),
                true
            );
        }

        var admin = access.IsPlatformOperator(actor.UserId)
            ? null
            : await admission.FindAdministratorAsync(actor.UserId, now, ct);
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
        journal.Record(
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
        );
        invitationRepository.Add(invitation);
        var response = SchoolRules.Invitation(invitation, null, now);
        await journal.CommitAsync(transaction, actor, ct);
        return new(operation, response, false);
    }

    public async Task<InvitationResponse> InvitationAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Id(id);
        await using var transaction = await admission.OpenForInvitationAsync(school, actor, write: false, ct);
        var i = await invitationRepository.FindAsync(id, ct) ?? throw new NotFoundException(FailureReasons.NotFound);
        if (
            i.TargetUserId != actor.UserId
            && !await CanIssueAsync(i.Role, actor.UserId, await unitOfWork.NowAsync(ct), ct)
        )
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        return await ToResponseAsync(i, ct);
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

        await using var transaction = await admission.OpenAsync(school, actor, administrator: true, write: false, ct);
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
            items.Add(await ToResponseAsync(row, ct));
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

    /// <summary>
    /// The invitations addressed to the actor, in every school or in one, oldest first, a page at a time. Each
    /// school is read in a transaction of its own and the pages are merged in the order of the cursor.
    /// </summary>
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

        var after = cursor is null ? null : ReadCursor(cursor);
        var result = new List<InvitationResponse>();
        var schools = school.HasValue
            ? new[] { school.Value }
            : await schoolRepository.ListIdsOfUserAsync(actor.UserId, actor.StudentId, ct);
        foreach (var schoolId in schools)
        {
            // Each school gives at most one page and one row more. No school can contribute a later row to the
            // merged page before its own first limit + 1 rows.
            result.AddRange(await PageOfSchoolAsync(schoolId, limit + 1, after, actor, ct));
        }

        var ordered = result
            .OrderBy(x => x.CreatedAt)
            .ThenBy(x => x.SchoolId)
            .ThenBy(x => x.InvitationId)
            .Take(limit + 1)
            .ToArray();
        var items = ordered.Take(limit).ToArray();
        var last = items.LastOrDefault();
        var next = ordered.Length > limit && last is not null ? WriteCursor(last) : null;
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        return new(items, next, clock.GetUtcNow());
    }

    private async Task<IEnumerable<InvitationResponse>> PageOfSchoolAsync(
        Guid school,
        int take,
        InvitationCursor? after,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await admission.OpenForInvitationAsync(school, actor, write: false, ct);
        var invitations = await invitationRepository.ListPageOfTargetAsync(actor.UserId, take, after, ct);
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
        return invitations
            .Select(i =>
                SchoolRules.Invitation(
                    i,
                    i.AcceptedOperationId is Guid accepted && outcomes.TryGetValue(accepted, out var status)
                        ? status
                        : null,
                    now
                )
            )
            .ToArray();
    }

    /// <summary>The cursor is the place of the last invitation of a page, as base64 of its JSON.</summary>
    private static InvitationCursor ReadCursor(string cursor)
    {
        try
        {
            if (cursor.Length > 512)
            {
                throw new BadRequestException(FailureReasons.ValidationFailed);
            }

            var after = JsonSerializer.Deserialize<InvitationCursor>(Convert.FromBase64String(cursor))
                ?? throw new BadRequestException(FailureReasons.ValidationFailed);
            SchoolRules.Id(after.School);
            SchoolRules.Id(after.Id);
            return after;
        }
        catch (Exception e) when (e is FormatException or JsonException)
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }
    }

    private static string WriteCursor(InvitationResponse last)
    {
        return Convert.ToBase64String(
            JsonSerializer.SerializeToUtf8Bytes(new InvitationCursor(last.CreatedAt, last.SchoolId, last.InvitationId))
        );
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
        await using var transaction = await admission.OpenForInvitationAsync(school, actor, write: true, ct);
        var i = await invitationRepository.FindAsync(id, ct) ?? throw new NotFoundException(FailureReasons.NotFound);
        if (!await CanIssueAsync(i.Role, actor.UserId, await unitOfWork.NowAsync(ct), ct))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        var prior = await journal.FindReplayAsync(operation, fingerprint, actor, ct);
        if (prior is not null)
        {
            return new(operation, await ToResponseAsync(i, ct), true);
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
        var op = journal.Record(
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
        var response = SchoolRules.Invitation(i, null, now);
        await journal.CommitAsync(transaction, actor, ct);
        return new(operation, response, false);
    }
}
