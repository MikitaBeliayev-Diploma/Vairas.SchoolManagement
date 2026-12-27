namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchoolService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    IOperationRepository operationRepository,
    ISchoolAdmission admission,
    IOperationJournal journal,
    TimeProvider clock
) : ISchoolService
{
    public async Task<IReadOnlyList<WorkspaceResponse>> WorkspacesAsync(SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        var result = new List<WorkspaceResponse>();
        foreach (var id in await schoolRepository.ListIdsOfUserAsync(actor.UserId, actor.StudentId, ct))
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(id, false, ct);
            var now = await unitOfWork.NowAsync(ct);
            var memberships = (await membershipRepository.ListOfUserAsync(actor.UserId, ct))
                .Where(x => SchoolRules.Effective(x, now))
                .ToArray();
            var row = await schoolRepository.FindAsync(id, ct);
            if (row is null || row.Status != SchoolStatus.Active || memberships.Length == 0)
            {
                continue;
            }

            var ids = memberships.Select(x => x.MembershipId).ToArray();
            var grants = await membershipRepository.ListGrantsAsync(ids, ct);
            result.Add(
                new(
                    id,
                    row.Name,
                    memberships.Select(x => x.Role.ToString()).Distinct().ToArray(),
                    grants
                        .Where(x => x.StartedAt <= now && (x.EndedAt == null || x.EndedAt > now))
                        .Select(x => x.Permission.ToString())
                        .Distinct()
                        .ToArray()
                )
            );
        }
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        return result.OrderBy(x => x.Name).ThenBy(x => x.SchoolId).ToArray();
    }

    private static SchoolResponse SchoolDto(School s) => new(s.SchoolId, s.Name, s.Status, s.Revision);

    public async Task<SchoolResponse> GetSchoolAsync(Guid school, SchoolActor actor, CancellationToken ct)
    {
        await using var transaction = await admission.Open(school, actor, false, false, ct);
        return SchoolDto((await schoolRepository.FindAsync(school, ct))!);
    }

    public async Task<MutationResponse<SchoolResponse>> RenameSchoolAsync(
        Guid school,
        Guid operation,
        RenameRequest request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(operation);
        SchoolRules.Revision(request.ExpectedRevision);
        var name = SchoolRules.Text(request.Name, 200);
        var fingerprint = SchoolRules.Fingerprint(
            "RenameSchool",
            school,
            new { request.ExpectedRevision, Name = name },
            actor
        );
        await using var transaction = await admission.Open(school, actor, true, true, ct);
        var prior = await journal.Replay(school, operation, fingerprint, actor, ct);
        var row = (await schoolRepository.FindAsync(school, ct))!;
        if (prior is not null)
        {
            return new(operation, SchoolDto(row), true);
        }

        SchoolRules.Match(request.ExpectedRevision, row.Revision);
        row.Name = name;
        row.Revision++;
        row.UpdatedAt = await unitOfWork.NowAsync(ct);
        operationRepository.Add(
            journal.Operation(
                school,
                operation,
                "RenameSchool",
                "School",
                school,
                fingerprint,
                actor,
                row.UpdatedAt,
                request.ExpectedRevision,
                row.Revision
            )
        );
        await journal.Finalize(transaction, actor, ct);
        return new(operation, SchoolDto(row), false);
    }

    public async Task RejectActivationAsync(
        Guid school,
        string target,
        Guid id,
        Guid operation,
        long? revision,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(operation);
        SchoolRules.Id(id);
        if (revision.HasValue)
        {
            SchoolRules.Revision(revision);
        }

        await using var transaction = await admission.Open(school, actor, true, false, ct);
        var exists = target switch
        {
            "Enrollment" => await enrollmentRepository.FindAsync(id, ct) is not null,
            "Group" => await trainingGroupRepository.FindAsync(id, ct) is not null,
            "Membership" => await membershipRepository.FindAsync(id, ct) is not null,
            "Branch" => await schoolRepository.FindBranchAsync(id, ct) is not null,
            "School" or "NewEnrollment" => true,
            _ => false,
        };
        if (!exists)
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        throw new ServiceUnavailableException(FailureReasons.ActivationIntegrationNotReady);
    }
}
