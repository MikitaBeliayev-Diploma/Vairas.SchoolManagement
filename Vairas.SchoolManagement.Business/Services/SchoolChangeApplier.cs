namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchoolChangeApplier(
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    IInvitationRepository invitationRepository
) : ISchoolChangeApplier
{
    /// <summary>
    /// The change was validated when it was recorded and Scheduling has agreed to it, so the rows it names exist.
    /// Every row it writes takes the time the change is effective from.
    /// </summary>
    public Task ApplyAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        LearningCompletionEvidence? completionEvidence,
        CancellationToken ct
    )
    {
        return request.Kind switch
        {
            SchoolChangeKinds.CreateEnrollment => CreateEnrollmentAsync(coordination, request, ct),
            SchoolChangeKinds.AcceptInvitation => AcceptInvitationAsync(coordination, request, ct),
            SchoolChangeKinds.EndEnrollment => EndEnrollmentAsync(coordination, request, completionEvidence, ct),
            SchoolChangeKinds.EndMembership => EndMembershipAsync(coordination, request, ct),
            SchoolChangeKinds.AssignGroup or SchoolChangeKinds.RemoveGroup => ChangeGroupOfEnrollmentAsync(
                coordination,
                request,
                ct
            ),
            SchoolChangeKinds.AssignTeacher => AssignTeacherAsync(coordination, request, ct),
            SchoolChangeKinds.SchoolStatus => ChangeSchoolStatusAsync(coordination, request, ct),
            SchoolChangeKinds.BranchStatus => ChangeBranchStatusAsync(coordination, request, ct),
            SchoolChangeKinds.GrantPermission => GrantPermissionAsync(coordination, request),
            SchoolChangeKinds.RevokePermission => RevokePermissionAsync(coordination, request, ct),
            _ => Task.CompletedTask,
        };
    }

    private async Task CreateEnrollmentAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        CancellationToken ct
    )
    {
        await EnsureMembershipAsync(coordination, request.UserId!.Value, SchoolRole.Student, ct);
        StartEnrollment(coordination, request);
    }

    private async Task AcceptInvitationAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        CancellationToken ct
    )
    {
        var invitation = (await invitationRepository.FindAsync(request.TargetId, ct))!;
        var membership = await EnsureMembershipAsync(coordination, coordination.ActorUserId, invitation.Role, ct);
        invitation.Status = InvitationStatus.Accepted;
        invitation.Revision++;
        invitation.AcceptedAt = coordination.EffectiveFrom;
        invitation.AcceptedOperationId = coordination.OperationId;
        invitation.ResultMembershipId = membership.MembershipId;
        if (invitation.Role == SchoolRole.Student)
        {
            StartEnrollment(coordination, request);
            invitation.ResultEnrollmentId = coordination.ResultId;
        }
    }

    private async Task EndEnrollmentAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        LearningCompletionEvidence? completionEvidence,
        CancellationToken ct
    )
    {
        var now = coordination.EffectiveFrom;
        var enrollment = (await enrollmentRepository.FindAsync(request.TargetId, ct))!;
        if (request.Status == "Completed" && completionEvidence is null)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        enrollmentRepository.Add(
            new EnrollmentStatusHistory
            {
                SchoolId = coordination.SchoolId,
                EnrollmentId = enrollment.EnrollmentId,
                EnrollmentRevision = enrollment.Revision + 1,
                FromStatus = enrollment.Status,
                ToStatus = Enum.Parse<EnrollmentStatus>(request.Status!),
                EffectiveAt = now,
                RecordedAt = now,
                OperationId = coordination.OperationId,
                CompletionEvidenceId = completionEvidence?.SnapshotId,
                CompletionDependencyRevision = completionEvidence?.DependencyRevision,
                CompletionVerifiedAt = completionEvidence?.VerifiedAt,
            }
        );
        enrollment.Status = Enum.Parse<EnrollmentStatus>(request.Status!);
        enrollment.EndedAt = now;
        enrollment.StatusChangedAt = now;
        enrollment.Revision++;
        enrollment.LastOperationId = coordination.OperationId;
    }

    /// <summary>The permissions of the membership end with it, and so do the groups of the teacher it belonged to.</summary>
    private async Task EndMembershipAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        CancellationToken ct
    )
    {
        var now = coordination.EffectiveFrom;
        var membership = (await membershipRepository.FindAsync(request.TargetId, ct))!;
        membership.EndedAt = now;
        membership.Revision++;
        membership.LastOperationId = coordination.OperationId;
        foreach (var grant in await membershipRepository.ListOpenGrantsAsync(membership.MembershipId, ct))
        {
            grant.EndedAt = now;
            grant.EndedOperationId = coordination.OperationId;
        }

        if (request.TeacherId is not Guid teacherId)
        {
            return;
        }

        foreach (var assignment in await trainingGroupRepository.ListOpenAssignmentsOfTeacherAsync(teacherId, ct))
        {
            assignment.EndedAt = now;
            assignment.Revision++;
            assignment.LastOperationId = coordination.OperationId;
        }
    }

    /// <summary>
    /// Puts the enrollment into the group or takes it out, and records the roster the group has from now on under a
    /// new revision. Earlier revisions of the roster stay as they were.
    /// </summary>
    private async Task ChangeGroupOfEnrollmentAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        CancellationToken ct
    )
    {
        var now = coordination.EffectiveFrom;
        var enrollment = (await enrollmentRepository.FindAsync(request.TargetId, ct))!;
        var group = (await trainingGroupRepository.FindAsync(request.GroupId!.Value, ct))!;
        StudentGroupMembership? added = null;
        if (request.Kind == SchoolChangeKinds.AssignGroup)
        {
            added = new StudentGroupMembership
            {
                MembershipId = Guid.NewGuid(),
                SchoolId = coordination.SchoolId,
                EnrollmentId = enrollment.EnrollmentId,
                GroupId = group.GroupId,
                JoinedAt = now,
                AssociationProgramVersionId = request.ProgramVersionId!.Value,
                AssociationVerifiedAt = now,
                Revision = 1,
                LastOperationId = coordination.OperationId,
            };
            trainingGroupRepository.Add(added);
        }
        else
        {
            var open = await trainingGroupRepository.ListOpenAssociationsAsync(
                group.GroupId,
                enrollment.EnrollmentId,
                ct
            );
            foreach (var association in open)
            {
                association.LeftAt = now;
                association.Revision++;
                association.LastOperationId = coordination.OperationId;
            }
        }

        group.MembershipRevision++;
        group.Revision++;
        group.LastOperationId = coordination.OperationId;
        enrollment.Revision++;
        enrollment.LastOperationId = coordination.OperationId;
        await RecordRosterAsync(coordination, group, enrollment, added, ct);
    }

    /// <summary>
    /// The roster is every learner still in the group. The enrollment that is being moved is left out of what was
    /// read, because its change is not saved yet, and is added again when it joins.
    /// </summary>
    private async Task RecordRosterAsync(
        SchoolCoordination coordination,
        TrainingGroup group,
        StudentEnrollment moved,
        StudentGroupMembership? added,
        CancellationToken ct
    )
    {
        var now = coordination.EffectiveFrom;
        trainingGroupRepository.Add(
            new GroupRosterRevision
            {
                GroupId = group.GroupId,
                SchoolId = coordination.SchoolId,
                MembershipRevision = group.MembershipRevision,
                RecordedAt = now,
                OperationId = coordination.OperationId,
            }
        );
        var associations = await trainingGroupRepository.ListAssociationsOfGroupAsync(group.GroupId, ct);
        var enrollments = await enrollmentRepository.ListAsync(ct);
        var roster = associations
            .Where(x => x.EnrollmentId != moved.EnrollmentId && (x.LeftAt == null || x.LeftAt > now))
            .Select(x => (Association: x, Enrollment: enrollments.Single(e => e.EnrollmentId == x.EnrollmentId)))
            .ToList();
        if (added is not null)
        {
            roster.Add((added, moved));
        }

        foreach (var (association, enrollment) in roster)
        {
            trainingGroupRepository.Add(
                new GroupRosterMember
                {
                    SchoolId = coordination.SchoolId,
                    GroupId = group.GroupId,
                    MembershipRevision = group.MembershipRevision,
                    MembershipId = association.MembershipId,
                    EnrollmentId = enrollment.EnrollmentId,
                    EnrollmentRevision = enrollment.Revision,
                    EnrollmentStatus = enrollment.Status,
                    CategoryCode = enrollment.CategoryCode,
                    StudentId = enrollment.StudentId,
                    JoinedAt = association.JoinedAt,
                    LeftAt = association.LeftAt,
                    EnrollmentStartedAt = enrollment.StartedAt,
                    EnrollmentEndedAt = enrollment.EndedAt,
                }
            );
        }
    }

    /// <summary>A group has one teacher at a time: the assignments it had end when the new one starts.</summary>
    private async Task AssignTeacherAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        CancellationToken ct
    )
    {
        var now = coordination.EffectiveFrom;
        var group = (await trainingGroupRepository.FindAsync(request.TargetId, ct))!;
        foreach (var prior in await trainingGroupRepository.ListOpenAssignmentsOfGroupAsync(group.GroupId, ct))
        {
            prior.EndedAt = now;
            prior.Revision++;
            prior.LastOperationId = coordination.OperationId;
        }

        trainingGroupRepository.Add(
            new TeacherGroupAssignment
            {
                AssignmentId = coordination.ResultId,
                SchoolId = coordination.SchoolId,
                GroupId = group.GroupId,
                TeacherId = request.TeacherId!.Value,
                AssignedAt = now,
                Revision = 1,
                LastOperationId = coordination.OperationId,
            }
        );
        group.Revision++;
        group.LastOperationId = coordination.OperationId;
    }

    private async Task ChangeSchoolStatusAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        CancellationToken ct
    )
    {
        var school = (await schoolRepository.FindAsync(coordination.SchoolId, ct))!;
        school.Status = Enum.Parse<SchoolStatus>(request.Status!);
    }

    private async Task ChangeBranchStatusAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        CancellationToken ct
    )
    {
        var branch = (await schoolRepository.FindBranchAsync(request.TargetId, ct))!;
        branch.Status = Enum.Parse<SchoolStatus>(request.Status!);
        branch.Revision++;
        branch.LastOperationId = coordination.OperationId;
    }

    private Task GrantPermissionAsync(SchoolCoordination coordination, SchoolChangeCommand request)
    {
        membershipRepository.Add(
            new MembershipPermissionGrant
            {
                GrantId = coordination.ResultId,
                SchoolId = coordination.SchoolId,
                MembershipId = request.TargetId,
                Permission = Enum.Parse<Permission>(request.Permission!),
                StartedAt = coordination.EffectiveFrom,
                GrantedOperationId = coordination.OperationId,
            }
        );
        return Task.CompletedTask;
    }

    private async Task RevokePermissionAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        CancellationToken ct
    )
    {
        var grant = (await membershipRepository.FindGrantAsync(request.TargetId, ct))!;
        grant.EndedAt = coordination.EffectiveFrom;
        grant.EndedOperationId = coordination.OperationId;
    }

    /// <summary>The membership the user has in that role now, or a new one that starts with the change.</summary>
    private async Task<SchoolMembership> EnsureMembershipAsync(
        SchoolCoordination coordination,
        Guid userId,
        SchoolRole role,
        CancellationToken ct
    )
    {
        var existing = (await membershipRepository.ListOfUserInRoleAsync(userId, role, ct)).FirstOrDefault(x =>
            SchoolRules.Effective(x, coordination.EffectiveFrom)
        );
        if (existing is not null)
        {
            return existing;
        }

        var membership = new SchoolMembership
        {
            MembershipId = coordination.ResultId,
            SchoolId = coordination.SchoolId,
            UserId = userId,
            Role = role,
            StartedAt = coordination.EffectiveFrom,
            Revision = 1,
            LastOperationId = coordination.OperationId,
        };
        membershipRepository.Add(membership);
        return membership;
    }

    /// <summary>A new active enrollment of the learner, with the first entry of its status history.</summary>
    private void StartEnrollment(SchoolCoordination coordination, SchoolChangeCommand request)
    {
        var now = coordination.EffectiveFrom;
        enrollmentRepository.Add(
            new StudentEnrollment
            {
                EnrollmentId = coordination.ResultId,
                SchoolId = coordination.SchoolId,
                StudentId = request.StudentId!.Value,
                CategoryCode = request.Category!,
                Status = EnrollmentStatus.Active,
                StatusChangedAt = now,
                StartedAt = now,
                Revision = 1,
                LastOperationId = coordination.OperationId,
            }
        );
        enrollmentRepository.Add(
            new EnrollmentStatusHistory
            {
                SchoolId = coordination.SchoolId,
                EnrollmentId = coordination.ResultId,
                EnrollmentRevision = 1,
                ToStatus = EnrollmentStatus.Active,
                EffectiveAt = now,
                RecordedAt = now,
                OperationId = coordination.OperationId,
            }
        );
    }
}
