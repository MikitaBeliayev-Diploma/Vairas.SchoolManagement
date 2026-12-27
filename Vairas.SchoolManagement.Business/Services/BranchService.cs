namespace Vairas.SchoolManagement.Business.Services;

public sealed class BranchService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    ISchoolAdmission admission,
    IOperationJournal journal
) : IBranchService
{
    public async Task<IReadOnlyList<BranchDto>> BranchesAsync(Guid school, SchoolActor actor, CancellationToken ct)
    {
        await using var transaction = await admission.OpenAsync(school, actor, administrator: false, write: false, ct);
        return (await schoolRepository.ListBranchesAsync(ct)).Select(x => x.ToDto()).OrderBy(x => x.BranchId).ToArray();
    }

    public async Task<BranchDto> BranchAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Id(id);
        await using var transaction = await admission.OpenAsync(school, actor, administrator: false, write: false, ct);
        return (
            await schoolRepository.FindBranchAsync(id, ct) ?? throw new NotFoundException(FailureReasons.NotFound)
        ).ToDto();
    }

    public async Task<MutationDto<BranchDto>> SaveBranchAsync(
        Guid school,
        Guid? id,
        Guid operation,
        SaveBranchCommand request,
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
        var fingerprint = CommandRules.Fingerprint(command, id, new { request, expected }, actor);
        await using var transaction = await admission.OpenAsync(school, actor, administrator: true, write: true, ct);
        var prior = await journal.FindReplayAsync(operation, fingerprint, actor, ct);
        var target = prior != null ? prior.TargetId : id;
        var row = target is Guid branchId ? await schoolRepository.FindBranchAsync(branchId, ct) : null;
        if (prior is not null)
        {
            return new(operation, (row ?? throw new NotFoundException(FailureReasons.NotFound)).ToDto(), true);
        }

        if (id.HasValue)
        {
            if (row is null)
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            SchoolRules.Match(expected!.Value, row.Revision);
            row.Change(
                request.Name,
                request.AddressLine,
                request.City,
                request.PostalCode,
                request.CountryCode,
                operation
            );
        }
        else
        {
            row = new()
            {
                BranchId = Guid.NewGuid(),
                SchoolId = school,
                Name = request.Name,
                AddressLine = request.AddressLine,
                City = request.City,
                PostalCode = request.PostalCode,
                CountryCode = request.CountryCode,
                Status = SchoolStatus.Active,
                Revision = 1,
                LastOperationId = operation,
            };
            schoolRepository.Add(row);
        }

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
        return new(operation, row.ToDto(), false);
    }

    /// <summary>Texts are trimmed and the country is two capital letters. The fingerprint is taken of the result.</summary>
    private static SaveBranchCommand Normalize(SaveBranchCommand request)
    {
        var normalized = new SaveBranchCommand(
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
