namespace Vairas.SchoolManagement.Business;

public sealed partial class SchoolService(
    IUnitOfWork unitOfWork,
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IMembershipReviewRepository membershipReviewRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    IInvitationRepository invitationRepository,
    IOperationRepository operationRepository,
    IIntegrationInboxRepository integrationInboxRepository,
    IUserActivity activity,
    SchoolAccessOptions access,
    TimeProvider clock,
    ISchoolSchedulingService? coordination = null,
    ISchoolSchedulingClient? schedulingClient = null
) : ISchoolService
{
    private bool Operator(Guid user) => access.PlatformOperatorUserIds.Contains(user);

    private async Task<IUnitOfWorkTransaction> Open(
        Guid school,
        SchoolActor actor,
        bool admin,
        bool write,
        CancellationToken ct
    )
    {
        SchoolRules.Id(school);
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        var transaction = await unitOfWork.BeginTransactionAsync(school, write, ct);
        try
        {
            var now = await unitOfWork.NowAsync(ct);
            SchoolRules.Fresh(actor, now);
            var memberships = await membershipRepository.ListOfUserAsync(actor.UserId, ct);
            if (
                !Operator(actor.UserId)
                && !memberships.Any(m =>
                    SchoolRules.Effective(m, now) && (!admin || m.Role == SchoolRole.Administrator)
                )
            )
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            if (write && await HasPendingCoordinationAsync(school, ct))
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }

            var row = await schoolRepository.FindAsync(school, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            if (row.Status != SchoolStatus.Active)
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private async Task<bool> HasPendingCoordinationAsync(Guid school, CancellationToken ct) =>
        (await operationRepository.ListPendingCoordinationAsync(ct)).Count > 0;

    private async Task<SchoolMembership?> Admin(Guid school, Guid user, DateTimeOffset now, CancellationToken ct) =>
        (await membershipRepository.ListOfUserInRoleAsync(user, SchoolRole.Administrator, ct)).SingleOrDefault(x =>
            SchoolRules.Effective(x, now)
        );

    private async Task<bool> CanGroup(Guid school, Guid group, SchoolActor actor, CancellationToken ct)
    {
        var now = await unitOfWork.NowAsync(ct);
        if (Operator(actor.UserId) || await Admin(school, actor.UserId, now, ct) is not null)
        {
            return true;
        }

        var roles = await membershipRepository.ListOfUserAsync(actor.UserId, ct);
        if (
            actor.TeacherId is Guid teacher
            && roles.Any(m => m.Role == SchoolRole.Teacher && SchoolRules.Effective(m, now))
            && (await trainingGroupRepository.ListAssignmentsOfTeacherInGroupAsync(group, teacher, ct)).Any(x =>
                x.AssignedAt <= now && (x.EndedAt == null || x.EndedAt > now)
            )
        )
        {
            return true;
        }

        if (
            actor.StudentId is not Guid student
            || !roles.Any(m => m.Role == SchoolRole.Student && SchoolRules.Effective(m, now))
        )
        {
            return false;
        }

        var enrollments = await enrollmentRepository.ListOfStudentAsync(student, ct);
        var ids = enrollments.Select(x => x.EnrollmentId).ToArray();
        return (await trainingGroupRepository.ListAssociationsOfGroupAndEnrollmentsAsync(group, ids, ct)).Any(x =>
            x.JoinedAt <= now && (x.LeftAt == null || x.LeftAt > now)
        );
    }

    private async Task<SchoolOperation?> Replay(
        Guid school,
        Guid operation,
        string fingerprint,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(operation);
        var prior = await operationRepository.FindAsync(operation, ct);
        if (prior is not null)
        {
            SchoolRules.Replay(prior, fingerprint, actor.UserId);
        }

        return prior;
    }

    private static SchoolOperation Operation(
        Guid school,
        Guid operation,
        string command,
        string kind,
        Guid target,
        string fingerprint,
        SchoolActor actor,
        DateTimeOffset now,
        long? expected,
        long result
    ) =>
        new()
        {
            SchoolId = school,
            OperationId = operation,
            CommandName = command,
            TargetKind = kind,
            TargetId = target,
            RequestFingerprint = fingerprint,
            ActorUserId = actor.UserId,
            Channel = OperationChannel.Web,
            Status = OperationStatus.Committed,
            RequestedAt = now,
            ResolvedAt = now,
            ExpectedRevision = expected,
            ResultingRevision = result,
            AuthorityBasis = "current school authority",
            OutcomeCode = "COMMITTED",
        };

    private async Task Finalize(IUnitOfWorkTransaction transaction, SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Fresh(actor, await unitOfWork.NowAsync(ct));
        await transaction.CommitAsync(ct);
    }

    private static SchoolResponse SchoolDto(School s) => new(s.SchoolId, s.Name, s.Status, s.Revision);

    public async Task<SchoolResponse> GetSchoolAsync(Guid school, SchoolActor actor, CancellationToken ct)
    {
        await using var transaction = await Open(school, actor, false, false, ct);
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
        await using var transaction = await Open(school, actor, true, true, ct);
        var prior = await Replay(school, operation, fingerprint, actor, ct);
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
            Operation(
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
        await Finalize(transaction, actor, ct);
        return new(operation, SchoolDto(row), false);
    }

    public async Task<IReadOnlyList<BranchResponse>> BranchesAsync(Guid school, SchoolActor actor, CancellationToken ct)
    {
        await using var transaction = await Open(school, actor, false, false, ct);
        return (await schoolRepository.ListBranchesAsync(ct))
            .Select(SchoolRules.Branch)
            .OrderBy(x => x.BranchId)
            .ToArray();
    }

    public async Task<BranchResponse> BranchAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Id(id);
        await using var transaction = await Open(school, actor, false, false, ct);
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
        request = new(
            SchoolRules.Text(request.Name, 200),
            SchoolRules.Optional(request.AddressLine, 300),
            SchoolRules.Optional(request.City, 120),
            SchoolRules.Optional(request.PostalCode, 30),
            SchoolRules.Optional(request.CountryCode, 2)?.ToUpperInvariant()
        );
        if (
            request.CountryCode is not null
            && (request.CountryCode.Length != 2 || request.CountryCode.Any(c => c is < 'A' or > 'Z'))
        )
        {
            throw new BadRequestException(FailureReasons.ValidationFailed);
        }

        var command = id.HasValue ? "UpdateBranch" : "CreateBranch";
        var fingerprint = SchoolRules.Fingerprint(command, id, new { request, expected }, actor);
        await using var transaction = await Open(school, actor, true, true, ct);
        var prior = await Replay(school, operation, fingerprint, actor, ct);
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
        operationRepository.Add(
            Operation(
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
            )
        );
        await Finalize(transaction, actor, ct);
        return new(operation, SchoolRules.Branch(row), false);
    }

    public async Task<IReadOnlyList<GroupResponse>> GroupsAsync(Guid school, SchoolActor actor, CancellationToken ct)
    {
        await using var transaction = await Open(school, actor, false, false, ct);
        var now = await unitOfWork.NowAsync(ct);
        var groups = await trainingGroupRepository.ListAsync(ct);
        if (Operator(actor.UserId) || await Admin(school, actor.UserId, now, ct) is not null)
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
        await using var transaction = await Open(school, actor, false, false, ct);
        if (!await CanGroup(school, id, actor, ct))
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
        await using var transaction = await Open(school, actor, true, true, ct);
        var prior = await Replay(school, operation, fingerprint, actor, ct);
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
            if (request.BranchId is Guid branch && await schoolRepository.FindActiveBranchAsync(branch, ct) is null)
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            row = new()
            {
                GroupId = Guid.NewGuid(),
                SchoolId = school,
                BranchId = request.BranchId,
                CategoryCode = request.CategoryCode,
                StartedAt = await unitOfWork.NowAsync(ct),
                Revision = 1,
                MembershipRevision = 1,
            };
            trainingGroupRepository.Add(row);
            trainingGroupRepository.Add(
                new GroupRosterRevision
                {
                    GroupId = row.GroupId,
                    SchoolId = school,
                    MembershipRevision = 1,
                    RecordedAt = row.StartedAt,
                    OperationId = operation,
                }
            );
        }
        row.Name = request.Name;
        row.LastOperationId = operation;
        operationRepository.Add(
            Operation(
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
            )
        );
        await Finalize(transaction, actor, ct);
        return new(operation, SchoolRules.Group(row), false);
    }

    public async Task<IReadOnlyList<MembershipResponse>> MembershipsAsync(
        Guid school,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        await using var transaction = await Open(school, actor, true, false, ct);
        return (await membershipRepository.ListAsync(ct))
            .Select(x => new MembershipResponse(x.MembershipId, x.UserId, x.Role, x.StartedAt, x.EndedAt, x.Revision))
            .ToArray();
    }

    /// <summary>Names of the people of the school for its current administrator only; a platform operator without an
    /// administrator membership is not told names. The membership snapshot closes before User Management is asked.</summary>
    public async Task<IReadOnlyList<SchoolPersonResponse>> PeopleAsync(
        Guid school,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        IReadOnlyList<SchoolMembership> memberships;
        DateTimeOffset now;
        await using (var transaction = await Open(school, actor, true, false, ct))
        {
            now = await unitOfWork.NowAsync(ct);
            if (await Admin(school, actor.UserId, now, ct) is null)
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            memberships = await membershipRepository.ListAsync(ct);
        }
        var users = memberships.Select(x => x.UserId).Distinct().ToArray();
        if (users.Length == 0)
        {
            return [];
        }

        var names = await activity.NamesAsync(users, ct);
        return names
            .Select(n => new SchoolPersonResponse(
                n.UserId,
                n.FirstName,
                n.LastName,
                memberships
                    .Where(m => m.UserId == n.UserId && SchoolRules.Effective(m, now))
                    .Select(m => m.Role.ToString())
                    .Distinct()
                    .Order()
                    .ToArray(),
                n.StudentId,
                n.TeacherId
            ))
            .OrderBy(x => x.LastName, StringComparer.CurrentCulture)
            .ThenBy(x => x.FirstName, StringComparer.CurrentCulture)
            .ThenBy(x => x.UserId)
            .ToArray();
    }

    public async Task<EnrollmentResponse> EnrollmentAsync(Guid school, Guid id, SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Id(id);
        await using var transaction = await Open(school, actor, false, false, ct);
        return await VisibleEnrollmentAsync(school, id, actor, ct);
    }

    /// <summary>
    /// The enrollment as the actor may see it: the learner themselves, an administrator, or a teacher of a group the
    /// enrollment is in now. It runs inside the open transaction of the school.
    /// </summary>
    private async Task<EnrollmentResponse> VisibleEnrollmentAsync(
        Guid school,
        Guid id,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        var row = await enrollmentRepository.FindAsync(id, ct) ?? throw new NotFoundException(FailureReasons.NotFound);
        if (
            !Operator(actor.UserId)
            && actor.StudentId != row.StudentId
            && await Admin(school, actor.UserId, await unitOfWork.NowAsync(ct), ct) is null
        )
        {
            if (actor.TeacherId is not Guid teacher)
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            var now = await unitOfWork.NowAsync(ct);
            var memberships = await membershipRepository.ListOfUserInRoleAsync(actor.UserId, SchoolRole.Teacher, ct);
            var groups = (await trainingGroupRepository.ListAssociationsOfEnrollmentAsync(id, ct))
                .Where(x => x.JoinedAt <= now && (x.LeftAt == null || x.LeftAt > now))
                .Select(x => x.GroupId)
                .ToArray();
            if (
                !memberships.Any(x => SchoolRules.Effective(x, now))
                || !(await trainingGroupRepository.ListAssignmentsOfTeacherInGroupsAsync(teacher, groups, ct)).Any(x =>
                    x.AssignedAt <= now && (x.EndedAt == null || x.EndedAt > now)
                )
            )
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }
        }
        return SchoolRules.Enrollment(row);
    }

    public async Task<IReadOnlyList<EnrollmentResponse>> MyEnrollmentsAsync(SchoolActor actor, CancellationToken ct)
    {
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        if (actor.StudentId is not Guid student)
        {
            return [];
        }

        var result = new List<EnrollmentResponse>();
        foreach (var school in await schoolRepository.ListIdsOfUserAsync(actor.UserId, student, ct))
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
            result.AddRange(
                (await enrollmentRepository.ListOfStudentAsync(student, ct)).Select(SchoolRules.Enrollment)
            );
        }
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        return result.OrderBy(x => x.SchoolId).ThenBy(x => x.EnrollmentId).ToArray();
    }

    public async Task<PlanningInputsResponse> PlanningAsync(Guid school, SchoolActor actor, CancellationToken ct)
    {
        await using var transaction = await Open(school, actor, true, false, ct);
        var now = await unitOfWork.NowAsync(ct);
        // AC-007: only what School itself knows is reported here. What Scheduling and Learning Tracking say about one draft
        // is kept with that draft (its missing items); this read never claims a gap it has not established.
        var missing = new List<string>();
        var groups = await trainingGroupRepository.ListCurrentAsync(now, ct);
        var enrollments = await enrollmentRepository.ListActiveAsync(ct);
        var memberships = await trainingGroupRepository.ListCurrentAssociationsAsync(now, ct);
        if (groups.Count == 0)
        {
            missing.Add("TrainingGroups");
        }

        if (enrollments.Count == 0)
        {
            missing.Add("ActiveEnrollments");
        }

        var gaps = enrollments
            .OrderBy(x => x.EnrollmentId)
            .Select(enrollment =>
            {
                var issues = new List<string>();
                var own = memberships
                    .Where(x => x.EnrollmentId == enrollment.EnrollmentId && groups.Any(g => g.GroupId == x.GroupId))
                    .ToArray();
                if (enrollment.StartedAt > now || enrollment.EndedAt <= now)
                {
                    issues.Add("EnrollmentNotEffective");
                }

                if (own.Length == 0)
                {
                    issues.Add("TrainingGroup");
                }

                if (own.Length == 0 || own.Any(x => x.AssociationProgramVersionId == Guid.Empty))
                {
                    issues.Add("ProgrammeAssociation");
                }

                if (
                    own.Any(x =>
                        groups.Any(g =>
                            g.GroupId == x.GroupId
                            && g.CategoryCode != null
                            && g.CategoryCode != enrollment.CategoryCode
                        )
                    )
                )
                {
                    issues.Add("GroupCategoryMismatch");
                }

                return new EnrollmentPlanningInputsResponse(enrollment.EnrollmentId, issues);
            })
            .ToArray();
        return new(school, missing.Count == 0 && gaps.All(x => x.MissingItems.Count == 0), missing)
        {
            Enrollments = gaps,
        };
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

        await using var transaction = await Open(school, actor, true, false, ct);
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
