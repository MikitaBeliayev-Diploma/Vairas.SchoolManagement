namespace Vairas.SchoolManagement.Business.Services;

public sealed class BranchService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    ISchoolAdmission admission,
    IOperationJournal journal
) : IBranchService
{
    public async Task<IReadOnlyList<BranchResponse>> BranchesAsync(Guid school, SchoolActor actor, CancellationToken ct)
    {
        await using var transaction = await admission.OpenAsync(school, actor, administrator: false, write: false, ct);
        return (await schoolRepository.ListBranchesAsync(ct))
            .Select(SchoolRules.Branch)
            .OrderBy(x => x.BranchId)
            .ToArray();
    }

    public async Task<BranchResponse> BranchAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Id(id);
        await using var transaction = await admission.OpenAsync(school, actor, administrator: false, write: false, ct);
        return SchoolRules.Branch(
            await schoolRepository.FindBranchAsync(id, ct) ?? throw new NotFoundException(FailureReasons.NotFound)
        );
    }

    public async Task<MutationResponse<BranchResponse>> SaveBranchAsync(
        Guid school,
        Guid? id,
        Guid operation,
        CreateBranchRequest request,
        long? expected,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(operation);
        if (id.HasValue)
        {
            SchoolRules.Id(id.Value);
            SchoolRules.Revision(expected);
        }
        request = Normalize(request);
        var command = id.HasValue ? "UpdateBranch" : "CreateBranch";
        var fingerprint = SchoolRules.Fingerprint(command, id, new { request, expected }, actor);
        await using var transaction = await admission.OpenAsync(school, actor, administrator: true, write: true, ct);
        var prior = await journal.FindReplayAsync(operation, fingerprint, actor, ct);
        var target = prior != null ? prior.TargetId : id;
        var row = target is Guid branchId ? await schoolRepository.FindBranchAsync(branchId, ct) : null;
        if (prior is not null)
        {
            return new(
                operation,
                SchoolRules.Branch(row ?? throw new NotFoundException(FailureReasons.NotFound)),
                true
            );
        }

        if (id.HasValue)
        {
            if (row is null)
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            SchoolRules.Match(expected!.Value, row.Revision);
            row.Revision++;
        }
        else
        {
            row = new()
            {
                BranchId = Guid.NewGuid(),
                SchoolId = school,
                Status = SchoolStatus.Active,
                Revision = 1,
            };
            schoolRepository.Add(row);
        }
        row.Name = request.Name;
        row.AddressLine = request.AddressLine;
        row.City = request.City;
        row.PostalCode = request.PostalCode;
        row.CountryCode = request.CountryCode;
        row.LastOperationId = operation;
        journal.Record(
            school,
            operation,
            command,
            "Branch",
            row.BranchId,
            fingerprint,
            actor,
            await unitOfWork.NowAsync(ct),
            expected,
            row.Revision
        );
        await journal.CommitAsync(transaction, actor, ct);
        return new(operation, SchoolRules.Branch(row), false);
    }

    /// <summary>Texts are trimmed and the country is two capital letters. The fingerprint is taken of the result.</summary>
    private static CreateBranchRequest Normalize(CreateBranchRequest request)
    {
        var normalized = new CreateBranchRequest(
            SchoolRules.Text(request.Name, 200),
            SchoolRules.Optional(request.AddressLine, 300),
            SchoolRules.Optional(request.City, 120),
            SchoolRules.Optional(request.PostalCode, 30),
            SchoolRules.Optional(request.CountryCode, 2)?.ToUpperInvariant()
        );
        if (
            normalized.CountryCode is not null
            && (normalized.CountryCode.Length != 2 || normalized.CountryCode.Any(c => c is < 'A' or > 'Z'))
        )
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        return normalized;
    }
}
