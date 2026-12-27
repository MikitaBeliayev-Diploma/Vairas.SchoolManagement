namespace Vairas.SchoolManagement.Business;

public sealed partial class SchoolSchedulingService
{
    private static SchoolChangeResponse Response(SchoolCoordination x) =>
        new(
            x.OperationId,
            x.SchoolId,
            x.State,
            x.ResultId,
            x.State is "LocalApplied" or "Committed" ? x.AfterRevision : x.BeforeRevision
        );

    public async Task<SchoolChangeResponse> ChangeAsync(
        Guid school,
        Guid operation,
        SchoolChangeRequest request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Id(school);
        SchoolRules.Id(operation);
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        if (!scheduling.Enabled)
        {
            throw new ServiceUnavailableException(FailureReasons.ActivationIntegrationNotReady);
        }

        var fingerprint = SchoolRules.Fingerprint("Coordinate:" + request.Kind, request.TargetId, request, actor);
        await activity.RequireActiveAsync(actor.UserId, ct);
        bool recorded;
        await using (var replay = await unitOfWork.BeginTransactionAsync(school, false, ct))
        {
            var saved = await operationRepository.FindCoordinationAsync(operation, ct);
            if (saved is not null && (saved.Fingerprint != fingerprint || saved.ActorUserId != actor.UserId))
            {
                throw new ConflictException(FailureReasons.IdempotencyKeyReused);
            }

            recorded = saved is not null;
            // AC-006: only a current administrator (or the platform operator) learns anything about the referenced
            // student, teacher, group or programme; everyone else gets the same 404 before any owner is asked.
            if (!recorded && request.Kind != "AcceptInvitation" && !Operator(actor.UserId))
            {
                var now = await unitOfWork.NowAsync(ct);
                if (
                    !(await membershipRepository.ListOfUserInRoleAsync(actor.UserId, SchoolRole.Administrator, ct)).Any(
                        x => Current(x, now)
                    )
                )
                {
                    throw new NotFoundException(FailureReasons.NotFound);
                }
            }
        }
        // The same command sent again continues the change it already recorded.
        if (recorded)
        {
            return await ResumeAsync(school, operation, ct);
        }

        Guid? targetUser = null;
        if (request.StudentId is Guid student)
        {
            var binding = await activity.BindingAsync("Student", student, ct);
            if (!binding.Active)
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            targetUser = binding.UserId;
        }
        if (request.TeacherId is Guid teacher)
        {
            var binding = await activity.BindingAsync("Teacher", teacher, ct);
            if (!binding.Active)
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            targetUser = binding.UserId;
        }
        if (request.Kind == "AcceptInvitation")
        {
            await using var read = await unitOfWork.BeginTransactionAsync(school, false, ct);
            var invitation = await invitationRepository.FindOfTargetAsync(request.TargetId, actor.UserId, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            var issuer = await operationRepository.FindAsync(invitation.IssuedOperationId, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            await activity.RequireActiveAsync(issuer.ActorUserId, ct);
            if (
                invitation.Role == SchoolRole.Student && actor.StudentId is null
                || invitation.Role == SchoolRole.Teacher && actor.TeacherId is null
                || invitation.Role == SchoolRole.Administrator && actor.AdministratorId is null
            )
            {
                throw new UnprocessableEntityException(FailureReasons.ProfileRequired);
            }

            request = request with
            {
                StudentId = invitation.Role == SchoolRole.Student ? actor.StudentId : null,
                UserId = actor.UserId,
                Status = invitation.Role.ToString(),
                Category = invitation.CategoryCode,
            };
        }
        else
        {
            request = request with { UserId = targetUser };
        }

        if (request.Kind == "EndMembership")
        {
            request = await MembershipResource(school, request, actor, ct);
        }

        if (request.Kind == "AssignGroup")
        {
            if (request.GroupId is not Guid group || request.ProgramVersionId is not Guid programme)
            {
                throw new BadRequestException(FailureReasons.ValidationFailed);
            }
            // A group of another school (or none) is denied here, before Learning is asked anything about it (AC-006).
            await using (var local = await unitOfWork.BeginTransactionAsync(school, false, ct))
            {
                if (await trainingGroupRepository.FindOpenAsync(group, ct) is null)
                {
                    throw new NotFoundException(FailureReasons.NotFound);
                }
            }

            await scheduling.ValidateProgrammeAsync(school, request.TargetId, group, programme, ct);
        }
        if (request.Kind == "EndEnrollment" && request.Status == "Completed")
        {
            if (learning is null)
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }

            await learning.RequireCurrentCompletionAsync(school, request.TargetId, ct);
        }
        if (request.Kind is "GrantPermission" or "RevokePermission")
        {
            if (!Operator(actor.UserId))
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            await using var read = await unitOfWork.BeginTransactionAsync(school, false, ct);
            var membership =
                request.Kind == "GrantPermission" ? await membershipRepository.FindAsync(request.TargetId, ct) : null;
            if (membership is not null)
            {
                await activity.RequireActiveAsync(membership.UserId, ct);
            }
        }
        await using (var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct))
        {
            var old = await operationRepository.FindCoordinationAsync(operation, ct);
            if (old is not null)
            {
                if (old.Fingerprint != fingerprint || old.ActorUserId != actor.UserId)
                {
                    throw new ConflictException(FailureReasons.IdempotencyKeyReused);
                }
            }
            else
            {
                // An Idempotency-Key already used by a different School command is a client error (409), never a server failure.
                if (await operationRepository.FindAsync(operation, ct) is not null)
                {
                    throw new ConflictException(FailureReasons.IdempotencyKeyReused);
                }

                var row = await schoolRepository.FindAsync(school, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                var now = await unitOfWork.NowAsync(ct);
                if ((await operationRepository.ListPendingCoordinationAsync(ct)).Count > 0)
                {
                    throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
                }

                await ValidateChange(school, request, actor.UserId, now, ct);
                var result = Guid.NewGuid();
                operationRepository.Add(
                    new SchoolCoordination
                    {
                        SchoolId = school,
                        OperationId = operation,
                        ActorUserId = actor.UserId,
                        Fingerprint = fingerprint,
                        CommandJson = CoordinationWire.Save(request),
                        BeforeRevision = row.Revision,
                        AfterRevision = row.Revision + 1,
                        EffectiveFrom = now,
                        ResultId = result,
                    }
                );
                operationRepository.Add(
                    new SchoolOperation
                    {
                        SchoolId = school,
                        OperationId = operation,
                        CommandName = "Coordinate:" + request.Kind,
                        TargetKind = request.Kind,
                        TargetId = request.TargetId,
                        ExpectedRevision = request.ExpectedRevision > 0 ? request.ExpectedRevision : null,
                        CoordinationRequired = true,
                        ExpectedSchoolRevision = row.Revision,
                        ActorUserId = actor.UserId,
                        Channel = OperationChannel.Web,
                        Status = OperationStatus.Pending,
                        RequestFingerprint = fingerprint,
                        RequestedAt = now,
                        AuthorityBasis = Operator(actor.UserId)
                            ? "configured platform operator"
                            : "current School authority",
                    }
                );
                await transaction.CommitAsync(ct);
            }
        }
        return await ResumeAsync(school, operation, ct);
    }

    private async Task ValidateChange(
        Guid school,
        SchoolChangeRequest r,
        Guid actor,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var roles = await membershipRepository.ListOfUserAsync(actor, ct);
        if (
            r.Kind != "AcceptInvitation"
            && !Operator(actor)
            && !roles.Any(x => x.Role == SchoolRole.Administrator && Current(x, now))
        )
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        switch (r.Kind)
        {
            case "CreateEnrollment":
                if (r.StudentId is null || r.UserId is null || string.IsNullOrWhiteSpace(r.Category))
                {
                    throw new BadRequestException(FailureReasons.ValidationFailed);
                }

                if (
                    (
                        await enrollmentRepository.ListActiveOfStudentInCategoryAsync(r.StudentId.Value, r.Category, ct)
                    ).Count > 0
                )
                {
                    throw new ConflictException(FailureReasons.EnrollmentExists);
                }

                break;
            case "AcceptInvitation":
                var i = await invitationRepository.FindOfTargetAsync(r.TargetId, actor, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                SchoolRules.Match(r.ExpectedRevision, i.Revision);
                SchoolRules.Pending(i, now);
                var issuer = await operationRepository.FindAsync(i.IssuedOperationId, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                if (
                    !Operator(issuer.ActorUserId)
                    && !(
                        await membershipRepository.ListOfUserInRoleAsync(
                            issuer.ActorUserId,
                            SchoolRole.Administrator,
                            ct
                        )
                    ).Any(x => Current(x, now))
                )
                {
                    throw new ForbiddenException(FailureReasons.AccessDenied);
                }

                break;
            case "EndEnrollment":
            case "AssignGroup":
            case "RemoveGroup":
                var e = await enrollmentRepository.FindAsync(r.TargetId, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                SchoolRules.Match(r.ExpectedRevision, e.Revision);
                if (e.Status != EnrollmentStatus.Active)
                {
                    throw new ConflictException(FailureReasons.RevisionConflict);
                }

                if (r.Kind == "EndEnrollment" && r.Status == "Completed" && learning is null)
                {
                    throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
                }

                if (
                    r.Kind == "EndEnrollment"
                    && r.Status is not ("Completed" or "Withdrawn" or "Transferred" or "Cancelled")
                )
                {
                    throw new BadRequestException(FailureReasons.ValidationFailed);
                }

                if (r.Kind == "AssignGroup" || r.Kind == "RemoveGroup")
                {
                    var g = (
                        r.GroupId is Guid groupId ? await trainingGroupRepository.FindOpenAsync(groupId, ct) : null
                    ) ?? throw new NotFoundException(FailureReasons.NotFound);
                    if (g.CategoryCode != e.CategoryCode)
                    {
                        throw new ConflictException(FailureReasons.CategoryMismatch);
                    }

                    var assigned = await trainingGroupRepository.ListOpenAssociationsOfEnrollmentAsync(
                        e.EnrollmentId,
                        ct
                    );
                    if (r.Kind == "AssignGroup" && assigned.Count > 0)
                    {
                        throw new ConflictException(FailureReasons.GroupReassignmentRequiresRemoval);
                    }

                    if (r.Kind == "RemoveGroup" && !assigned.Any(x => x.GroupId == g.GroupId))
                    {
                        throw new NotFoundException(FailureReasons.NotFound);
                    }
                }
                if (
                    r.Kind == "EndEnrollment"
                    && (await trainingGroupRepository.ListOpenAssociationsOfEnrollmentAsync(e.EnrollmentId, ct)).Count
                        > 0
                )
                {
                    throw new ConflictException(FailureReasons.RemoveGroupFirst);
                }

                break;
            case "EndMembership":
            case "GrantPermission":
                var m = await membershipRepository.FindAsync(r.TargetId, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                if (!Current(m, now))
                {
                    throw new ConflictException(FailureReasons.RevisionConflict);
                }

                if (r.Kind == "EndMembership")
                {
                    SchoolRules.Match(r.ExpectedRevision, m.Revision);
                }
                else if (
                    !Operator(actor)
                    || r.Permission is not ("SchoolRuleOwner" or "Assessor")
                    || (
                        r.Permission == "SchoolRuleOwner"
                            ? m.Role != SchoolRole.Administrator
                            : m.Role != SchoolRole.Teacher
                    )
                )
                {
                    throw new ForbiddenException(FailureReasons.AccessDenied);
                }
                else if (
                    (await membershipRepository.ListOpenGrantsAsync(m.MembershipId, ct)).Any(x =>
                        x.Permission.ToString() == r.Permission
                    )
                )
                {
                    // The database allows one grant of a permission at a time; saying so here keeps the change from
                    // being recorded and then failing when it is applied.
                    throw new ConflictException(FailureReasons.RelationshipConflict);
                }

                break;
            case "RevokePermission":
                if (!Operator(actor))
                {
                    throw new ForbiddenException(FailureReasons.AccessDenied);
                }

                if (await membershipRepository.FindOpenGrantAsync(r.TargetId, ct) is null)
                {
                    throw new NotFoundException(FailureReasons.NotFound);
                }

                break;
            case "AssignTeacher":
                var group = await trainingGroupRepository.FindAsync(r.TargetId, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                SchoolRules.Match(r.ExpectedRevision, group.Revision);
                if (
                    r.UserId is not Guid teacherUser
                    || !(await membershipRepository.ListOfUserInRoleAsync(teacherUser, SchoolRole.Teacher, ct)).Any(x =>
                        Current(x, now)
                    )
                )
                {
                    throw new ForbiddenException(FailureReasons.AccessDenied);
                }

                break;
            case "SchoolStatus":
                var schoolRow = await schoolRepository.FindAsync(school, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                SchoolRules.Match(r.ExpectedRevision, schoolRow.Revision);
                if (r.Status is not ("Active" or "Inactive"))
                {
                    throw new BadRequestException(FailureReasons.ValidationFailed);
                }

                break;
            case "BranchStatus":
                var branch = await schoolRepository.FindBranchAsync(r.TargetId, ct)
                    ?? throw new NotFoundException(FailureReasons.NotFound);
                SchoolRules.Match(r.ExpectedRevision, branch.Revision);
                if (r.Status is not ("Active" or "Inactive"))
                {
                    throw new BadRequestException(FailureReasons.ValidationFailed);
                }

                break;
            default:
                throw new BadRequestException(FailureReasons.ValidationFailed);
        }
    }

    public async Task<SchoolChangeResponse> ResumeAsync(Guid school, Guid operation, CancellationToken ct)
    {
        if (!scheduling.Enabled)
        {
            throw new ServiceUnavailableException(FailureReasons.ActivationIntegrationNotReady);
        }

        SchoolCoordination initial;
        await using (var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct))
        {
            initial = await operationRepository.FindCoordinationAsync(operation, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
        }

        if (initial.State is "Committed" or "Aborted")
        {
            return Response(initial);
        }

        if (initial.State == "AbortPending")
        {
            return await FinishAbort(school, operation, ct);
        }

        if (initial.State == "Pending")
        {
            await activity.RequireActiveAsync(initial.ActorUserId, ct);
        }

        var command = CoordinationWire.Read<SchoolChangeRequest>(initial.CommandJson);
        if (initial.TransitionJson.Length == 0)
        {
            var transition = await BuildTransition(initial, command, ct);
            await using var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct);
            var row = (await operationRepository.FindCoordinationAsync(operation, ct))!;
            if (row.State != "Pending")
            {
                return Response(row);
            }

            if (row.TransitionJson.Length == 0)
            {
                row.TransitionJson = CoordinationWire.Save(transition);
                row.PayloadHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(row.TransitionJson)));
                await transaction.CommitAsync(ct);
            }
            initial = row;
        }
        if (initial.State == "Pending")
        {
            try
            {
                var prepared = await scheduling.PrepareAsync(
                    CoordinationWire.Read<SchedulingTransition>(initial.TransitionJson),
                    ct
                );
                if (
                    prepared.OperationId != operation
                    || prepared.SchoolId != school
                    || prepared.Revision != initial.AfterRevision
                    || prepared.Status is not ("Prepared" or "Committed")
                )
                {
                    throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
                }
            }
            catch (ConflictException)
            {
                await using var rejected = await unitOfWork.BeginTransactionAsync(school, true, ct);
                var rejectedRow = (await operationRepository.FindCoordinationAsync(operation, ct))!;
                if (rejectedRow.State == "Pending")
                {
                    rejectedRow.State = "Aborted";
                    var op = (await operationRepository.FindAsync(operation, ct))!;
                    op.Status = OperationStatus.Rejected;
                    op.ResolvedAt = await unitOfWork.NowAsync(ct);
                    op.OutcomeCode = "SCHEDULING_REJECTED";
                    await rejected.CommitAsync(ct);
                }
                throw;
            }
            // A prepared barrier remains until authoritative local apply/abort is resolved, even if this process stops here.
            LearningCompletionEvidence? completionEvidence = null;
            if (command.Kind == "EndEnrollment" && command.Status == "Completed")
            {
                if (learning is null)
                {
                    throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
                }

                completionEvidence = await learning.RequireCurrentCompletionAsync(school, command.TargetId, ct);
            }
            await using var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct);
            var row = (await operationRepository.FindCoordinationAsync(operation, ct))!;
            if (row.State == "Pending")
            {
                var schoolRow = (await schoolRepository.FindAsync(school, ct))!;
                if (schoolRow.Revision != row.BeforeRevision)
                {
                    throw new ConflictException(FailureReasons.RevisionConflict);
                }

                if (completionEvidence is not null && completionEvidence.ValidUntil <= clock.GetUtcNow())
                {
                    throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
                }

                await ApplyChange(row, command, ct, completionEvidence);
                schoolRow.Revision = row.AfterRevision;
                schoolRow.UpdatedAt = clock.GetUtcNow();
                row.State = "LocalApplied";
                await QueueLearningEvents(row, command, ct);
                var op = (await operationRepository.FindAsync(operation, ct))!;
                op.Status = OperationStatus.ReconciliationPending;
                op.ResultingSchoolRevision = row.AfterRevision;
                await transaction.CommitAsync(ct);
            }
        }
        await using (var current = await unitOfWork.BeginTransactionAsync(school, false, ct))
        {
            var state = (await operationRepository.FindCoordinationAsync(operation, ct))!.State;
            if (state == "AbortPending")
            {
                return await FinishAbort(school, operation, ct);
            }

            if (state == "Aborted")
            {
                return Response((await operationRepository.FindCoordinationAsync(operation, ct))!);
            }
        }
        var finished = await scheduling.FinishAsync(school, operation, "commit", ct);
        if (
            finished.OperationId != operation
            || finished.SchoolId != school
            || finished.Status != "Committed"
            || finished.Revision != initial.AfterRevision
        )
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        await using (var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct))
        {
            var row = (await operationRepository.FindCoordinationAsync(operation, ct))!;
            if (row.State == "LocalApplied")
            {
                row.State = "Committed";
                var op = (await operationRepository.FindAsync(operation, ct))!;
                op.Status = OperationStatus.Committed;
                op.ResolvedAt = await unitOfWork.NowAsync(ct);
                op.OutcomeCode = "COMMITTED";
                await transaction.CommitAsync(ct);
            }
            return Response(row);
        }
    }

    private async Task<SchedulingTransition> BuildTransition(
        SchoolCoordination row,
        SchoolChangeRequest r,
        CancellationToken ct
    )
    {
        var kind = r.Kind switch
        {
            "AssignGroup" or "RemoveGroup" => "Group",
            "SchoolStatus" => "School",
            "BranchStatus" => "Branch",
            "EndEnrollment" => "Enrollment",
            "EndMembership" => "Membership",
            "AssignTeacher" => "Group",
            _ => "Membership",
        };
        var target = r.GroupId ?? r.TargetId;
        var rosters = new List<SchedulingRosterChange>();
        string? resourceKind = null;
        Guid? resourceId = null;
        var reduces =
            r.Kind is "EndEnrollment" or "EndMembership" or "AssignTeacher"
            || r.Kind is "SchoolStatus" or "BranchStatus" && r.Status == "Inactive";
        if (r.Kind is "AssignGroup" or "RemoveGroup")
        {
            var impacts = await scheduling.ImpactsAsync(row.SchoolId, "Group", target, row.EffectiveFrom, ct);
            await using var transaction = await unitOfWork.BeginTransactionAsync(row.SchoolId, false, ct);
            var group = (await trainingGroupRepository.FindAsync(target, ct))!;
            var members = await trainingGroupRepository.ListAssociationsOfGroupAsync(target, ct);
            var enrollments = await enrollmentRepository.ListAsync(ct);
            foreach (var lesson in impacts)
            {
                var participants = members
                    .Where(x =>
                        x.EnrollmentId != r.TargetId
                        && SchoolRules.Covers(x.JoinedAt, x.LeftAt, lesson.StartsAt, lesson.EndsAt)
                    )
                    .Select(x => enrollments.Single(e => e.EnrollmentId == x.EnrollmentId))
                    .Where(e => SchoolRules.Covers(e.StartedAt, e.EndedAt, lesson.StartsAt, lesson.EndsAt))
                    .Select(e => new SchedulingParticipant(e.EnrollmentId, e.StudentId))
                    .ToList();
                if (r.Kind == "AssignGroup")
                {
                    var added = enrollments.Single(e => e.EnrollmentId == r.TargetId);
                    participants.Add(new(added.EnrollmentId, added.StudentId));
                }
                rosters.Add(
                    new(
                        lesson.LessonId,
                        lesson.Version,
                        group.MembershipRevision + 1,
                        participants.OrderBy(x => x.StudentId).ToArray()
                    )
                );
            }
        }
        if (reduces)
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(row.SchoolId, false, ct);
            if (r.Kind == "EndEnrollment")
            {
                resourceKind = "Student";
                resourceId = (await enrollmentRepository.FindAsync(r.TargetId, ct))!.StudentId;
            }
            if (r.Kind == "EndMembership")
            {
                var membership = (await membershipRepository.FindAsync(r.TargetId, ct))!;
                if (r.TeacherId is Guid teacher)
                {
                    resourceKind = "Instructor";
                    resourceId = teacher;
                }
                else if (r.StudentId is Guid student)
                {
                    resourceKind = "Student";
                    resourceId = student;
                }
                else if (membership.Role != SchoolRole.Administrator)
                {
                    kind = "School";
                    target = row.SchoolId;
                }
            }
        }
        return new(
            row.SchoolId,
            row.OperationId,
            row.ActorUserId,
            row.BeforeRevision,
            row.AfterRevision,
            kind,
            target,
            row.EffectiveFrom,
            reduces,
            resourceKind,
            resourceId,
            rosters.ToArray()
        );
    }

    private async Task ApplyChange(
        SchoolCoordination c,
        SchoolChangeRequest r,
        CancellationToken ct,
        LearningCompletionEvidence? completionEvidence = null
    )
    {
        var school = c.SchoolId;
        var operation = c.OperationId;
        var now = c.EffectiveFrom;
        async Task<SchoolMembership> EnsureMembership(Guid user, SchoolRole role)
        {
            var existing = (await membershipRepository.ListOfUserInRoleAsync(user, role, ct)).FirstOrDefault(x =>
                Current(x, now)
            );
            if (existing is not null)
            {
                return existing;
            }

            var m = new SchoolMembership
            {
                MembershipId = c.ResultId,
                SchoolId = school,
                UserId = user,
                Role = role,
                StartedAt = now,
                Revision = 1,
                LastOperationId = operation,
            };
            membershipRepository.Add(m);
            return m;
        }
        switch (r.Kind)
        {
            case "CreateEnrollment":
                await EnsureMembership(r.UserId!.Value, SchoolRole.Student);
                enrollmentRepository.Add(
                    new StudentEnrollment
                    {
                        EnrollmentId = c.ResultId,
                        SchoolId = school,
                        StudentId = r.StudentId!.Value,
                        CategoryCode = r.Category!,
                        Status = EnrollmentStatus.Active,
                        StatusChangedAt = now,
                        StartedAt = now,
                        Revision = 1,
                        LastOperationId = operation,
                    }
                );
                enrollmentRepository.Add(
                    new EnrollmentStatusHistory
                    {
                        SchoolId = school,
                        EnrollmentId = c.ResultId,
                        EnrollmentRevision = 1,
                        ToStatus = EnrollmentStatus.Active,
                        EffectiveAt = now,
                        RecordedAt = now,
                        OperationId = operation,
                    }
                );
                break;
            case "AcceptInvitation":
                var invitation = (await invitationRepository.FindAsync(r.TargetId, ct))!;
                var membership = await EnsureMembership(c.ActorUserId, invitation.Role);
                invitation.Status = InvitationStatus.Accepted;
                invitation.Revision++;
                invitation.AcceptedAt = now;
                invitation.AcceptedOperationId = operation;
                invitation.ResultMembershipId = membership.MembershipId;
                if (invitation.Role == SchoolRole.Student)
                {
                    enrollmentRepository.Add(
                        new StudentEnrollment
                        {
                            EnrollmentId = c.ResultId,
                            SchoolId = school,
                            StudentId = r.StudentId!.Value,
                            CategoryCode = r.Category!,
                            Status = EnrollmentStatus.Active,
                            StatusChangedAt = now,
                            StartedAt = now,
                            Revision = 1,
                            LastOperationId = operation,
                        }
                    );
                    invitation.ResultEnrollmentId = c.ResultId;
                    enrollmentRepository.Add(
                        new EnrollmentStatusHistory
                        {
                            SchoolId = school,
                            EnrollmentId = c.ResultId,
                            EnrollmentRevision = 1,
                            ToStatus = EnrollmentStatus.Active,
                            EffectiveAt = now,
                            RecordedAt = now,
                            OperationId = operation,
                        }
                    );
                }
                break;
            case "EndEnrollment":
                var e = (await enrollmentRepository.FindAsync(r.TargetId, ct))!;
                if (r.Status == "Completed" && completionEvidence is null)
                {
                    throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
                }

                enrollmentRepository.Add(
                    new EnrollmentStatusHistory
                    {
                        SchoolId = school,
                        EnrollmentId = e.EnrollmentId,
                        EnrollmentRevision = e.Revision + 1,
                        FromStatus = e.Status,
                        ToStatus = Enum.Parse<EnrollmentStatus>(r.Status!),
                        EffectiveAt = now,
                        RecordedAt = now,
                        OperationId = operation,
                        CompletionEvidenceId = completionEvidence?.SnapshotId,
                        CompletionDependencyRevision = completionEvidence?.DependencyRevision,
                        CompletionVerifiedAt = completionEvidence?.VerifiedAt,
                    }
                );
                e.Status = Enum.Parse<EnrollmentStatus>(r.Status!);
                e.EndedAt = now;
                e.StatusChangedAt = now;
                e.Revision++;
                e.LastOperationId = operation;
                break;
            case "EndMembership":
                var m = (await membershipRepository.FindAsync(r.TargetId, ct))!;
                m.EndedAt = now;
                m.Revision++;
                m.LastOperationId = operation;
                foreach (var grant in await membershipRepository.ListOpenGrantsAsync(m.MembershipId, ct))
                {
                    grant.EndedAt = now;
                    grant.EndedOperationId = operation;
                }
                if (r.TeacherId is Guid endedTeacher)
                {
                    foreach (
                        var assignment in await trainingGroupRepository.ListOpenAssignmentsOfTeacherAsync(
                            endedTeacher,
                            ct
                        )
                    )
                    {
                        assignment.EndedAt = now;
                        assignment.Revision++;
                        assignment.LastOperationId = operation;
                    }
                }

                break;
            case "AssignGroup":
            case "RemoveGroup":
                var enrollment = (await enrollmentRepository.FindAsync(r.TargetId, ct))!;
                var group = (await trainingGroupRepository.FindAsync(r.GroupId!.Value, ct))!;
                StudentGroupMembership? addedAssociation = null;
                if (r.Kind == "AssignGroup")
                {
                    addedAssociation = new StudentGroupMembership
                    {
                        MembershipId = Guid.NewGuid(),
                        SchoolId = school,
                        EnrollmentId = enrollment.EnrollmentId,
                        GroupId = group.GroupId,
                        JoinedAt = now,
                        AssociationProgramVersionId = r.ProgramVersionId!.Value,
                        AssociationVerifiedAt = now,
                        Revision = 1,
                        LastOperationId = operation,
                    };
                    trainingGroupRepository.Add(addedAssociation);
                }
                else
                {
                    foreach (
                        var association in await trainingGroupRepository.ListOpenAssociationsAsync(
                            group.GroupId,
                            enrollment.EnrollmentId,
                            ct
                        )
                    )
                    {
                        association.LeftAt = now;
                        association.Revision++;
                        association.LastOperationId = operation;
                    }
                }

                group.MembershipRevision++;
                group.Revision++;
                group.LastOperationId = operation;
                enrollment.Revision++;
                enrollment.LastOperationId = operation;
                trainingGroupRepository.Add(
                    new GroupRosterRevision
                    {
                        GroupId = group.GroupId,
                        SchoolId = school,
                        MembershipRevision = group.MembershipRevision,
                        RecordedAt = now,
                        OperationId = operation,
                    }
                );
                var associations = await trainingGroupRepository.ListAssociationsOfGroupAsync(group.GroupId, ct);
                var all = await enrollmentRepository.ListAsync(ct);
                var roster = associations
                    .Where(x => x.EnrollmentId != enrollment.EnrollmentId && (x.LeftAt == null || x.LeftAt > now))
                    .Select(x => (Association: x, Enrollment: all.Single(e => e.EnrollmentId == x.EnrollmentId)))
                    .ToList();
                if (r.Kind == "AssignGroup")
                {
                    roster.Add((addedAssociation!, enrollment));
                }

                foreach (var pair in roster)
                {
                    trainingGroupRepository.Add(
                        new GroupRosterMember
                        {
                            SchoolId = school,
                            GroupId = group.GroupId,
                            MembershipRevision = group.MembershipRevision,
                            MembershipId = pair.Association.MembershipId,
                            EnrollmentId = pair.Enrollment.EnrollmentId,
                            EnrollmentRevision = pair.Enrollment.Revision,
                            EnrollmentStatus = pair.Enrollment.Status,
                            CategoryCode = pair.Enrollment.CategoryCode,
                            StudentId = pair.Enrollment.StudentId,
                            JoinedAt = pair.Association.JoinedAt,
                            LeftAt = pair.Association.LeftAt,
                            EnrollmentStartedAt = pair.Enrollment.StartedAt,
                            EnrollmentEndedAt = pair.Enrollment.EndedAt,
                        }
                    );
                }

                break;
            case "AssignTeacher":
                var g = (await trainingGroupRepository.FindAsync(r.TargetId, ct))!;
                foreach (var prior in await trainingGroupRepository.ListOpenAssignmentsOfGroupAsync(g.GroupId, ct))
                {
                    prior.EndedAt = now;
                    prior.Revision++;
                    prior.LastOperationId = operation;
                }
                trainingGroupRepository.Add(
                    new TeacherGroupAssignment
                    {
                        AssignmentId = c.ResultId,
                        SchoolId = school,
                        GroupId = g.GroupId,
                        TeacherId = r.TeacherId!.Value,
                        AssignedAt = now,
                        Revision = 1,
                        LastOperationId = operation,
                    }
                );
                g.Revision++;
                g.LastOperationId = operation;
                break;
            case "SchoolStatus":
                (await schoolRepository.FindAsync(school, ct))!.Status = Enum.Parse<SchoolStatus>(r.Status!);
                break;
            case "BranchStatus":
                var b = (await schoolRepository.FindBranchAsync(r.TargetId, ct))!;
                b.Status = Enum.Parse<SchoolStatus>(r.Status!);
                b.Revision++;
                b.LastOperationId = operation;
                break;
            case "GrantPermission":
                membershipRepository.Add(
                    new MembershipPermissionGrant
                    {
                        GrantId = c.ResultId,
                        SchoolId = school,
                        MembershipId = r.TargetId,
                        Permission = Enum.Parse<Permission>(r.Permission!),
                        StartedAt = now,
                        GrantedOperationId = operation,
                    }
                );
                break;
            case "RevokePermission":
                var p = (await membershipRepository.FindGrantAsync(r.TargetId, ct))!;
                p.EndedAt = now;
                p.EndedOperationId = operation;
                break;
        }
    }

    private async Task<SchoolChangeRequest> MembershipResource(
        Guid school,
        SchoolChangeRequest request,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolMembership member;
        Guid[] candidates;
        await using (var read = await unitOfWork.BeginTransactionAsync(school, false, ct))
        {
            var roles = await membershipRepository.ListOfUserAsync(actor.UserId, ct);
            if (
                !Operator(actor.UserId)
                && !roles.Any(x => x.Role == SchoolRole.Administrator && Current(x, clock.GetUtcNow()))
            )
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            member = await membershipRepository.FindAsync(request.TargetId, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            candidates =
                member.Role == SchoolRole.Student
                    ? (await enrollmentRepository.ListAsync(ct)).Select(x => x.StudentId).Distinct().ToArray()
                : member.Role == SchoolRole.Teacher
                    ? (await trainingGroupRepository.ListTeacherAssignmentsAsync(ct))
                        .Select(x => x.TeacherId)
                        .Distinct()
                        .ToArray()
                : [];
        }
        if (member.Role == SchoolRole.Teacher)
        {
            candidates = candidates
                .Concat(
                    (await scheduling.ImpactsAsync(school, "School", school, clock.GetUtcNow(), ct)).Select(x =>
                        x.TeacherId
                    )
                )
                .Distinct()
                .ToArray();
        }

        foreach (var id in candidates)
        {
            var binding = await activity.BindingAsync(
                member.Role == SchoolRole.Teacher ? "Teacher" : "Student",
                id,
                ct
            );
            if (binding.UserId == member.UserId)
            {
                return request with
                {
                    UserId = member.UserId,
                    TeacherId = member.Role == SchoolRole.Teacher ? id : null,
                    StudentId = member.Role == SchoolRole.Student ? id : null,
                };
            }
        }
        // Without a retained owner binding, use the conservative whole-school future-allocation fence.
        return request with { UserId = member.UserId };
    }

    public async Task<SchoolChangeResponse> OutcomeAsync(
        Guid school,
        Guid operation,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var row = await operationRepository.FindCoordinationAsync(operation, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        if (row.ActorUserId != actor.UserId && !Operator(actor.UserId))
        {
            throw new NotFoundException(FailureReasons.NotFound);
        }

        return Response(row);
    }

    public async Task<SchedulingDecision> DecisionAsync(Guid school, Guid operation, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(school, false, ct);
        var row = await operationRepository.FindCoordinationAsync(operation, ct)
            ?? throw new NotFoundException(FailureReasons.NotFound);
        return new(
            school,
            operation,
            row.BeforeRevision,
            row.AfterRevision,
            row.PayloadHash,
            row.State is "LocalApplied" or "Committed",
            row.State == "AbortPending" ? "Aborted" : row.State
        );
    }

    public async Task<SchoolChangeResponse> AbortAsync(
        Guid school,
        Guid operation,
        string reason,
        SchoolActor actor,
        CancellationToken ct
    )
    {
        SchoolRules.Fresh(actor, clock.GetUtcNow());
        SchoolRules.Text(reason, 500);
        if (!Operator(actor.UserId))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        await activity.RequireActiveAsync(actor.UserId, ct);
        await using (var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct))
        {
            var row = await operationRepository.FindCoordinationAsync(operation, ct)
                ?? throw new NotFoundException(FailureReasons.NotFound);
            if (row.State is "LocalApplied" or "Committed")
            {
                throw new ConflictException(FailureReasons.LocalCommitCannotAbort);
            }

            if (row.State == "Aborted")
            {
                return Response(row);
            }

            if (row.State == "Pending")
            {
                var op = (await operationRepository.FindAsync(operation, ct))!;
                var now = clock.GetUtcNow();
                operationRepository.Add(
                    new SchoolOperation
                    {
                        OperationId = Guid.NewGuid(),
                        SchoolId = school,
                        CommandName = "AbortCoordination",
                        TargetKind = "ActivationOperation",
                        TargetId = operation,
                        ActorUserId = actor.UserId,
                        Channel = OperationChannel.Web,
                        Status = OperationStatus.Committed,
                        RequestFingerprint = SchoolRules.Fingerprint(
                            "AbortCoordination",
                            operation,
                            new { reason },
                            actor
                        ),
                        RequestedAt = now,
                        ResolvedAt = now,
                        Reason = reason,
                        AuthorityBasis = "configured platform operator",
                        OutcomeCode = "ABORT_REQUESTED",
                    }
                );
                if (row.TransitionJson.Length == 0)
                {
                    row.State = "Aborted";
                    op.Status = OperationStatus.Rejected;
                    op.ResolvedAt = await unitOfWork.NowAsync(ct);
                    op.OutcomeCode = "OPERATOR_ABORTED";
                    await transaction.CommitAsync(ct);
                    return Response(row);
                }
                row.State = "AbortPending";
                op.Status = OperationStatus.ReconciliationPending;
                op.OutcomeCode = "OPERATOR_ABORT_REQUESTED";
                await transaction.CommitAsync(ct);
            }
        }
        return await FinishAbort(school, operation, ct);
    }

    private async Task<SchoolChangeResponse> FinishAbort(Guid school, Guid operation, CancellationToken ct)
    {
        var result = await scheduling.FinishAsync(school, operation, "abort", ct);
        if (result.SchoolId != school || result.OperationId != operation || result.Status != "Aborted")
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(school, true, ct);
        var row = (await operationRepository.FindCoordinationAsync(operation, ct))!;
        if (row.State == "AbortPending")
        {
            row.State = "Aborted";
            var op = (await operationRepository.FindAsync(operation, ct))!;
            op.Status = OperationStatus.Rejected;
            op.ResolvedAt = await unitOfWork.NowAsync(ct);
            op.OutcomeCode = "OPERATOR_ABORTED";
            await transaction.CommitAsync(ct);
        }
        return Response(row);
    }
}
