namespace Vairas.SchoolManagement.Business.Services;

public sealed class SchoolChangeApplier(
    ISchoolRepository schoolRepository,
    IMembershipRepository membershipRepository,
    IEnrollmentRepository enrollmentRepository,
    ITrainingGroupRepository trainingGroupRepository,
    IInvitationRepository invitationRepository
) : ISchoolChangeApplier
{
    public async Task ApplyChange(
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
                SchoolRules.Effective(x, now)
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
}
