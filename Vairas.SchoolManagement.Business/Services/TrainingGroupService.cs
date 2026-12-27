namespace Vairas.SchoolManagement.Business.Services;

public sealed class TrainingGroupService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    ISchoolAdmission admission,
    IOperationJournal journal,
    SchoolAccessOptions access
) : ITrainingGroupService
{
    public async Task<IReadOnlyList<GroupResponse>> GroupsAsync(Guid school, SchoolActor actor, CancellationToken ct)
    {
        await using var transaction = await admission.OpenAsync(school, actor, administrator: false, write: false, ct);
        var now = await unitOfWork.NowAsync(ct);
        var groups = await trainingGroupRepository.ListAsync(ct);
        if (
            access.IsPlatformOperator(actor.UserId)
            || await admission.FindAdministratorAsync(actor.UserId, now, ct) is not null
        )
        {
            return groups.Select(SchoolRules.Group).OrderBy(x => x.GroupId).ToArray();
        }

        var roles = await membershipRepository.ListOfUserAsync(actor.UserId, ct);
        var visible = new HashSet<Guid>();
        if (
            actor.TeacherId is Guid teacher
            && roles.Any(x => x.Role == SchoolRole.Teacher && SchoolRules.Effective(x, now))
        )
        {
            visible.UnionWith(
                (await trainingGroupRepository.ListAssignmentsOfTeacherAsync(teacher, ct))
                    .Where(x => x.AssignedAt <= now && (x.EndedAt == null || x.EndedAt > now))
                    .Select(x => x.GroupId)
            );
        }

        if (
            actor.StudentId is Guid student
            && roles.Any(x => x.Role == SchoolRole.Student && SchoolRules.Effective(x, now))
        )
        {
            var enrollments = (await enrollmentRepository.ListOfStudentAsync(student, ct))
                .Select(x => x.EnrollmentId)
                .ToArray();
            visible.UnionWith(
                (await trainingGroupRepository.ListAssociationsOfEnrollmentsAsync(enrollments, ct))
                    .Where(x => x.JoinedAt <= now && (x.LeftAt == null || x.LeftAt > now))
                    .Select(x => x.GroupId)
            );
        }
        return groups
            .Where(x => visible.Contains(x.GroupId))
            .Select(SchoolRules.Group)
            .OrderBy(x => x.GroupId)
            .ToArray();
    }

    public async Task<GroupResponse> GroupAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Id(id);
        await using var transaction = await admission.OpenAsync(school, actor, administrator: false, write: false, ct);
        if (!await admission.CanSeeGroupAsync(id, actor, ct))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        return SchoolRules.Group(
            await trainingGroupRepository.FindAsync(id, ct) ?? throw new NotFoundException(FailureReasons.NotFound)
        );
    }

    public async Task<MutationResponse<GroupResponse>> SaveGroupAsync(
        Guid school,
        Guid? id,
        Guid operation,
        CreateGroupRequest request,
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
        if (request.BranchId.HasValue)
        {
            SchoolRules.Id(request.BranchId.Value);
        }

        request = new(
            SchoolRules.Text(request.Name, 200),
            request.BranchId,
            SchoolRules.Optional(request.CategoryCode, 20)
        );
        var command = id.HasValue ? "RenameGroup" : "CreateGroup";
        var fingerprint = SchoolRules.Fingerprint(command, id, new { request, expected }, actor);
        await using var transaction = await admission.OpenAsync(school, actor, administrator: true, write: true, ct);
        var prior = await journal.FindReplayAsync(operation, fingerprint, actor, ct);
        var target = prior != null ? prior.TargetId : id;
        var row = target is Guid groupId ? await trainingGroupRepository.FindAsync(groupId, ct) : null;
        if (prior is not null)
        {
            return new(operation, SchoolRules.Group(row ?? throw new NotFoundException(FailureReasons.NotFound)), true);
        }

        if (id.HasValue)
        {
            if (row is null)
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            SchoolRules.Match(expected!.Value, row.Revision);
            if (request.BranchId != row.BranchId || request.CategoryCode != row.CategoryCode)
            {
                throw new ServiceUnavailableException(FailureReasons.ActivationIntegrationNotReady);
            }

            row.Revision++;
        }
        else
        {
            row = await AddGroupAsync(school, operation, request, ct);
        }

        row.Name = request.Name;
        row.LastOperationId = operation;
        journal.Record(
            school,
            operation,
            command,
            "TrainingGroup",
            row.GroupId,
            fingerprint,
            actor,
            await unitOfWork.NowAsync(ct),
            expected,
            row.Revision
        );
        await journal.CommitAsync(transaction, actor, ct);
        return new(operation, SchoolRules.Group(row), false);
    }

    /// <summary>A new group starts now, in an active branch if it names one, with the first revision of an empty roster.</summary>
    private async Task<TrainingGroup> AddGroupAsync(
        Guid school,
        Guid operation,
        CreateGroupRequest request,
        CancellationToken ct
    )
    {
        if (request.BranchId is Guid branchId && await schoolRepository.FindActiveBranchAsync(branchId, ct) is null)
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        var group = new TrainingGroup
        {
            GroupId = Guid.NewGuid(),
            SchoolId = school,
            BranchId = request.BranchId,
            CategoryCode = request.CategoryCode,
            StartedAt = await unitOfWork.NowAsync(ct),
            Revision = 1,
            MembershipRevision = 1,
        };
        trainingGroupRepository.Add(group);
        trainingGroupRepository.Add(
            new GroupRosterRevision
            {
                GroupId = group.GroupId,
                SchoolId = school,
                MembershipRevision = 1,
                RecordedAt = group.StartedAt,
                OperationId = operation,
            }
        );
        return group;
    }
}
