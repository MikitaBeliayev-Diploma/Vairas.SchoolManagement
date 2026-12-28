namespace Vairas.SchoolManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class SchedulingCoordinationTests : BusinessFixture
{
    private TestScheduling Client = null!;
    private SchoolChangeService Changes => Store.Create<SchoolChangeService>(Activity, Access, Client, Clock);
    private SchoolChangeCoordinator Coordination =>
        Store.Create<SchoolChangeCoordinator>(Activity, Access, Client, Clock);
    private SchedulingAuthorityService SchedulingAuthority =>
        Store.Create<SchedulingAuthorityService>(Activity, Access, Client, Clock);
    private SchedulingReferenceService References =>
        Store.Create<SchedulingReferenceService>(Activity, Access, Client, Clock);

    [SetUp]
    public void Configure()
    {
        Client = new();
        Access.PlatformOperatorUserIds = [AdminUser];
    }

    [Test]
    public void Non_administrator_learns_nothing_about_referenced_group_programme_or_student()
    {
        // AC-006: the owners are not asked before the caller is known to administer the school, so a foreign or
        // inapplicable group/programme and an unknown student all look the same as a plain denial.
        Member(Target, SchoolRole.Teacher);
        Client.ProgrammeRefusal = "PROGRAMME_NOT_APPLICABLE";
        foreach (var actor in new[] { Actor(Other), Actor(Target) })
        {
            var assign = Expect.ThrowsBusinessAsync(async () =>
                await Changes.ChangeAsync(
                    School,
                    Guid.NewGuid(),
                    new("AssignGroup", Enrollment, 1, GroupId: Guid.NewGuid(), ProgramVersionId: Guid.NewGuid()),
                    actor,
                    default
                )
            );
            Assert.That((assign.HttpStatus(), assign.Reason.Code), Is.EqualTo((404, "NOT_FOUND")));
            var enrol = Expect.ThrowsBusinessAsync(async () =>
                await Changes.ChangeAsync(
                    School,
                    Guid.NewGuid(),
                    new("CreateEnrollment", Guid.NewGuid(), StudentId: Guid.NewGuid(), Category: "B"),
                    actor,
                    default
                )
            );
            Assert.That((enrol.HttpStatus(), enrol.Reason.Code), Is.EqualTo((404, "NOT_FOUND")));
        }
        Assert.That(Store.Commits, Is.Zero);
    }

    [Test]
    public async Task An_own_teacher_whose_membership_ended_is_named_but_a_stranger_is_denied()
    {
        // AC-009 / AC-010: a teacher who belonged to the school but cannot be planned now is reported, so the draft can be
        // saved with the problem; a teacher who never belonged to it is a plain denial.
        var ended = Member(Target, SchoolRole.Teacher);
        ended.EndedAt = Clock.Now.AddHours(-1);
        Activity.Bindings[Teacher] = new("Teacher", Teacher, Target, true);
        var result = await References.PlanningReferencesAsync(new(School, AdminUser, [], [], [Teacher]), default);
        Assert.That((result.Allowed, result.IneligibleTeacherIds), Is.EqualTo((true, new[] { Teacher })));
        var stranger = Guid.NewGuid();
        Activity.Bindings[stranger] = new("Teacher", stranger, Other, true);
        Assert.That(
            Expect
                .ThrowsBusinessAsync(async () =>
                    await References.PlanningReferencesAsync(new(School, AdminUser, [], [], [stranger]), default)
                )
                .HttpStatus(),
            Is.EqualTo(403)
        );
    }

    [Test]
    public void A_group_of_another_school_is_denied_before_Learning_is_asked()
    {
        // AC-006: the administrator names a group that is not this school's: a plain 404, and Learning is never asked
        // (its refusal would otherwise surface as a different outcome).
        Client.ProgrammeRefusal = "PROGRAMME_NOT_APPLICABLE";
        var error = Expect.ThrowsBusinessAsync(async () =>
            await Changes.ChangeAsync(
                School,
                Guid.NewGuid(),
                new("AssignGroup", Enrollment, 1, GroupId: Guid.NewGuid(), ProgramVersionId: Guid.NewGuid()),
                Admin,
                default
            )
        );
        Assert.That((error.HttpStatus(), error.Reason.Code), Is.EqualTo((404, "NOT_FOUND")));
    }

    [TestCase("completed enrollment", "REVISION_CONFLICT")]
    [TestCase("another category", "CATEGORY_MISMATCH")]
    [TestCase("unavailable programme version", "PROGRAMME_NOT_APPLICABLE")]
    [TestCase("already in a group", "GROUP_REASSIGNMENT_REQUIRES_REMOVAL")]
    public async Task A_learner_who_cannot_join_the_group_is_refused_and_keeps_the_association(
        string obstacle,
        string reason
    )
    {
        // AC-005.
        var enrollment = Enroll();
        var group = TrainingGroup();
        group.CategoryCode = "B";
        var command = new SchoolChangeCommand(
            "AssignGroup",
            Enrollment,
            1,
            GroupId: Group,
            ProgramVersionId: Guid.NewGuid()
        );
        switch (obstacle)
        {
            case "completed enrollment":
                enrollment.Status = EnrollmentStatus.Completed;
                // Learning has no answer for such an enrollment, so it must not be asked.
                Client.ProgrammeRefusal = "PROGRAMME_NOT_APPLICABLE";
                break;
            case "another category":
                group.CategoryCode = "A";
                break;
            case "unavailable programme version":
                Client.ProgrammeRefusal = reason;
                break;
            default:
                await Changes.ChangeAsync(School, Guid.NewGuid(), command, Admin, default);
                command = command with { ExpectedRevision = 2, ProgramVersionId = Guid.NewGuid() };
                break;
        }

        var before = Association();
        var error = Expect.ThrowsBusinessAsync(async () =>
            await Changes.ChangeAsync(School, Guid.NewGuid(), command, Admin, default)
        );

        Assert.That((error.HttpStatus(), error.Reason.Code), Is.EqualTo((409, reason)));
        Assert.That(Association(), Is.EqualTo(before));
    }

    /// <summary>Everything a group assignment changes, read again from the store.</summary>
    private string Association()
    {
        var enrollment = Store.Rows.OfType<StudentEnrollment>().Single();
        var group = Store.Rows.OfType<TrainingGroup>().Single();
        var memberships = Store
            .Rows.OfType<StudentGroupMembership>()
            .Select(x => $"{x.GroupId} {x.AssociationProgramVersionId} {x.LeftAt}");
        return $"{enrollment.Revision} {enrollment.Status} {group.MembershipRevision} [{string.Join(", ", memberships)}]";
    }

    [Test]
    public async Task Enrollment_activation_is_recoverable_and_not_effective_before_Scheduling_finalization()
    {
        Activity.Bindings[Student] = new("Student", Student, Target, true);
        var operation = Guid.NewGuid();
        var command = new SchoolChangeCommand("CreateEnrollment", School, StudentId: Student, Category: "B");
        Client.FailFinish = true;
        Expect.ThrowsBusinessAsync(async () => await Changes.ChangeAsync(School, operation, command, Admin, default));
        var pending = await Changes.OutcomeAsync(School, operation, Admin, default);
        Assert.That(pending.State, Is.EqualTo("LocalApplied"));
        Expect.ThrowsBusinessAsync(async () => await SchedulingAuthority.AccessAsync(School, AdminUser, default));
        Client.FailFinish = false;
        var result = await Coordination.ResumeAsync(School, operation, default);
        Assert.That(result.State, Is.EqualTo("Committed"));
        Assert.That(
            (await Changes.ChangeAsync(School, operation, command, Admin, default)).ResultId,
            Is.EqualTo(result.ResultId)
        );
        Assert.That(Store.Rows.OfType<StudentEnrollment>().Count(), Is.EqualTo(1));
        Assert.That((await Changes.DecisionAsync(School, operation, default)).LocalApplied, Is.True);
    }

    [Test]
    public async Task First_administrator_invitation_uses_durable_activation()
    {
        var issued = await Invitations.IssueAsync(
            School,
            Guid.NewGuid(),
            new(Target, SchoolRole.Administrator),
            Admin,
            default
        );
        var accepted = await Changes.ChangeAsync(
            School,
            Guid.NewGuid(),
            new("AcceptInvitation", issued.Resource.InvitationId, 1),
            Actor(Target),
            default
        );
        Assert.That(accepted.State, Is.EqualTo("Committed"));
        Assert.That(
            Store.Rows.OfType<SchoolMembership>().Any(x => x.UserId == Target && x.Role == SchoolRole.Administrator),
            Is.True
        );
    }

    [Test]
    public async Task Reusing_another_commands_idempotency_key_is_a_conflict_not_a_server_failure()
    {
        // Found by the live acceptance run: accepting with the key that issued the invitation produced HTTP 500.
        var key = Guid.NewGuid();
        var issued = await Invitations.IssueAsync(School, key, new(Target, SchoolRole.Administrator), Admin, default);
        var error = Expect.ThrowsBusinessAsync(async () =>
            await Changes.ChangeAsync(
                School,
                key,
                new("AcceptInvitation", issued.Resource.InvitationId, 1),
                Actor(Target),
                default
            )
        );
        Assert.That((error.HttpStatus(), error.Reason.Code), Is.EqualTo((409, "IDEMPOTENCY_KEY_REUSED")));
        Assert.That(Store.Rows.OfType<SchoolCoordination>(), Is.Empty);
        Assert.That(Store.Rows.OfType<SchoolMembership>().Any(x => x.UserId == Target), Is.False);
        Assert.That(
            (
                await Changes.ChangeAsync(
                    School,
                    Guid.NewGuid(),
                    new("AcceptInvitation", issued.Resource.InvitationId, 1),
                    Actor(Target),
                    default
                )
            ).State,
            Is.EqualTo("Committed")
        );
    }

    [Test]
    public async Task Permission_grants_are_platform_only_role_bound_and_revocable()
    {
        var membership = Store.Rows.OfType<SchoolMembership>().Single(x => x.UserId == AdminUser);
        var op = Guid.NewGuid();
        var grant = await Changes.ChangeAsync(
            School,
            op,
            new("GrantPermission", membership.MembershipId, Permission: "SchoolRuleOwner"),
            Admin,
            default
        );
        Assert.That((await SchedulingAuthority.AccessAsync(School, AdminUser, default)).RuleOwner, Is.True);
        await Changes.ChangeAsync(
            School,
            Guid.NewGuid(),
            new("RevokePermission", grant.ResultId, Reason: "Revoked"),
            Admin,
            default
        );
        Assert.That((await SchedulingAuthority.AccessAsync(School, AdminUser, default)).RuleOwner, Is.False);
        var teacher = Member(Target, SchoolRole.Teacher);
        Access.PlatformOperatorUserIds = [];
        Expect.ThrowsBusinessAsync(async () =>
            await Changes.ChangeAsync(
                School,
                Guid.NewGuid(),
                new("GrantPermission", teacher.MembershipId, Permission: "Assessor"),
                Admin,
                default
            )
        );
    }

    [Test]
    public async Task A_permission_the_membership_already_holds_is_refused_before_the_change_is_recorded()
    {
        // The database allows one grant of a permission at a time. The service says so itself, so the change never
        // reaches Scheduling and no coordination is left waiting.
        var membership = Store.Rows.OfType<SchoolMembership>().Single(x => x.UserId == AdminUser);
        await Changes.ChangeAsync(
            School,
            Guid.NewGuid(),
            new("GrantPermission", membership.MembershipId, Permission: "SchoolRuleOwner"),
            Admin,
            default
        );
        var recorded = Store.Rows.OfType<SchoolCoordination>().Count();

        var refused = Expect.ThrowsBusinessAsync(async () =>
            await Changes.ChangeAsync(
                School,
                Guid.NewGuid(),
                new("GrantPermission", membership.MembershipId, Permission: "SchoolRuleOwner"),
                Admin,
                default
            )
        );

        Assert.That((refused.HttpStatus(), refused.Reason.Code), Is.EqualTo((409, "RELATIONSHIP_CONFLICT")));
        Assert.That(Store.Rows.OfType<SchoolCoordination>().Count(), Is.EqualTo(recorded));
        Assert.That(Store.Rows.OfType<MembershipPermissionGrant>().Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task Group_changes_prepare_complete_rosters_and_preserve_historical_revisions()
    {
        Activity.Bindings[Student] = new("Student", Student, Target, true);
        var enrollment = await Changes.ChangeAsync(
            School,
            Guid.NewGuid(),
            new("CreateEnrollment", School, StudentId: Student, Category: "B"),
            Admin,
            default
        );
        Store.Rows.Add(
            new TrainingGroup
            {
                LastOperationId = Guid.NewGuid(),
                GroupId = Group,
                SchoolId = School,
                CategoryCode = "B",
                Name = "Group",
                Revision = 1,
                MembershipRevision = 1,
                StartedAt = Clock.Now.AddDays(-1),
            }
        );
        Store.Rows.Add(
            new GroupRosterRevision
            {
                OperationId = Guid.NewGuid(),
                SchoolId = School,
                GroupId = Group,
                MembershipRevision = 1,
                RecordedAt = Clock.Now,
            }
        );
        Client.Impacts =
        [
            new(
                Guid.NewGuid(),
                School,
                "Theory",
                "Scheduled",
                1,
                Clock.Now.AddDays(1),
                Clock.Now.AddDays(1).AddMinutes(45),
                null,
                null,
                Teacher,
                null,
                null,
                null,
                Group,
                1
            ),
        ];
        await Changes.ChangeAsync(
            School,
            Guid.NewGuid(),
            new("AssignGroup", enrollment.ResultId, 1, GroupId: Group, ProgramVersionId: Guid.NewGuid()),
            Admin,
            default
        );
        Assert.That(
            Client.Transitions.Values.Last().Rosters.Single().Participants.Single().StudentId,
            Is.EqualTo(Student)
        );
        Assert.That(Store.Rows.OfType<GroupRosterRevision>().Count(), Is.EqualTo(2));
        var assigned = Store.Rows.OfType<SchoolLearningOutbox>().Single(x => x.EventType == "StudentAssignedToGroup");
        Assert.That(assigned.AggregateId, Is.EqualTo(Group));
        Assert.That(
            assigned.Payload,
            Does.Contain(enrollment.ResultId.ToString("D")).And.Contain(Group.ToString("D")).And.Contain("effectiveAt")
        );
        // Removal when no future lessons remain still writes a new retained empty basis.
        Client.Impacts = [];
        await Changes.ChangeAsync(
            School,
            Guid.NewGuid(),
            new("RemoveGroup", enrollment.ResultId, 2, GroupId: Group),
            Admin,
            default
        );
        Assert.That(Store.Rows.OfType<StudentGroupMembership>().Single().LeftAt, Is.Not.Null);
        Assert.That(Store.Rows.OfType<GroupRosterRevision>().Count(), Is.EqualTo(3));
        Assert.That(
            Store.Rows.OfType<SchoolLearningOutbox>().Single(x => x.EventType == "StudentRemovedFromGroup").Payload,
            Does.Contain(Group.ToString("D"))
        );
    }

    [Test]
    public async Task Student_and_teacher_snapshots_require_exact_scope_interval_and_bindings()
    {
        var branch = Guid.NewGuid();
        Member(Target, SchoolRole.Teacher);
        Member(Other, SchoolRole.Student);
        Activity.Bindings[Teacher] = new("Teacher", Teacher, Target, true);
        Activity.Bindings[Student] = new("Student", Student, Other, true);
        Store.Rows.Add(
            new Branch
            {
                LastOperationId = Guid.NewGuid(),
                SchoolId = School,
                BranchId = branch,
                Name = "Branch",
                Status = SchoolStatus.Active,
                Revision = 1,
            }
        );
        Store.Rows.Add(
            new StudentEnrollment
            {
                LastOperationId = Guid.NewGuid(),
                SchoolId = School,
                EnrollmentId = Enrollment,
                StudentId = Student,
                CategoryCode = "B",
                Status = EnrollmentStatus.Active,
                StartedAt = Clock.Now.AddDays(-1),
                Revision = 1,
            }
        );
        var input = new LessonPlacement(
            School,
            branch,
            Teacher,
            "B",
            Clock.Now.AddDays(1),
            Clock.Now.AddDays(1).AddMinutes(45),
            Enrollment,
            Student,
            Guid.NewGuid()
        );
        var result = await SchedulingAuthority.SnapshotAsync(new(input, AdminUser), default);
        Assert.That(result.StudentId, Is.EqualTo(Student));
        Expect.ThrowsBusinessAsync(async () =>
            await SchedulingAuthority.SnapshotAsync(new(input with { StudentId = Guid.NewGuid() }, AdminUser), default)
        );
        Expect.ThrowsBusinessAsync(async () =>
            await SchedulingAuthority.SnapshotAsync(new(input with { Category = "C" }, AdminUser), default)
        );
    }

    [Test]
    public async Task An_identity_hold_blocks_booking_until_an_administrator_records_the_correction()
    {
        // AC-087: nothing is merged or guessed; the enrollment is simply not planned or booked while the hold is open.
        var branch = Guid.NewGuid();
        Member(Target, SchoolRole.Teacher);
        Member(Other, SchoolRole.Student);
        Activity.Bindings[Teacher] = new("Teacher", Teacher, Target, true);
        Activity.Bindings[Student] = new("Student", Student, Other, true);
        Store.Rows.Add(
            new Branch
            {
                LastOperationId = Guid.NewGuid(),
                SchoolId = School,
                BranchId = branch,
                Name = "Branch",
                Status = SchoolStatus.Active,
                Revision = 1,
            }
        );
        Store.Rows.Add(
            new StudentEnrollment
            {
                LastOperationId = Guid.NewGuid(),
                SchoolId = School,
                EnrollmentId = Enrollment,
                StudentId = Student,
                CategoryCode = "B",
                Status = EnrollmentStatus.Active,
                StartedAt = Clock.Now.AddDays(-1),
                Revision = 1,
            }
        );
        var input = new LessonPlacement(
            School,
            branch,
            Teacher,
            "B",
            Clock.Now.AddDays(1),
            Clock.Now.AddDays(1).AddMinutes(45),
            Enrollment,
            Student,
            Guid.NewGuid()
        );
        var operation = Guid.NewGuid();
        Assert.That(
            Expect
                .ThrowsBusinessAsync(async () =>
                    await Reviews.RaiseIdentityHoldAsync(School, Enrollment, new("ANYTHING"), operation, Admin, default)
                )
                .Reason.Code,
            Is.EqualTo("VALIDATION_FAILED")
        );
        var hold = await Reviews.RaiseIdentityHoldAsync(
            School,
            Enrollment,
            new("IDENTITY_DUPLICATE_SUSPECTED"),
            operation,
            Admin,
            default
        );
        Assert.That(
            (hold.TargetKind, hold.TargetId, hold.SubjectUserId, hold.ResolvedAt),
            Is.EqualTo(("Enrollment", Enrollment, Other, (DateTimeOffset?)null))
        );
        Assert.That(
            await Reviews.RaiseIdentityHoldAsync(
                School,
                Enrollment,
                new("IDENTITY_DUPLICATE_SUSPECTED"),
                operation,
                Admin,
                default
            ),
            Is.EqualTo(hold),
            "a repeated request is replayed"
        );
        Assert.That(
            Expect
                .ThrowsBusinessAsync(async () =>
                    await Reviews.RaiseIdentityHoldAsync(
                        School,
                        Enrollment,
                        new("IDENTITY_UNVERIFIED"),
                        Guid.NewGuid(),
                        Admin,
                        default
                    )
                )
                .Reason.Code,
            Is.EqualTo("IDENTITY_HOLD_EXISTS")
        );
        var blocked = Expect.ThrowsBusinessAsync(async () =>
            await SchedulingAuthority.SnapshotAsync(new(input, AdminUser), default)
        );
        Assert.That((blocked.HttpStatus(), blocked.Reason.Code), Is.EqualTo((409, "IDENTITY_UNRESOLVED")));
        // The hold stops new allocations only: an existing lesson is still read and completed, and only the administrator is told why.
        Assert.That(
            (await SchedulingAuthority.SnapshotAsync(new(input, AdminUser, false), default)).StudentId,
            Is.EqualTo(Student)
        );
        Assert.That(
            (await SchedulingAuthority.SnapshotAsync(new(input, Other, false), default)).StudentId,
            Is.EqualTo(Student)
        );
        Assert.That(
            Expect
                .ThrowsBusinessAsync(async () => await SchedulingAuthority.SnapshotAsync(new(input, Other), default))
                .HttpStatus(),
            Is.EqualTo(403)
        );
        await Reviews.ResolveMembershipReviewAsync(
            School,
            hold.ReviewId,
            new("Identity checked against the passport; one person."),
            Admin,
            default
        );
        Assert.That(
            (await SchedulingAuthority.SnapshotAsync(new(input, AdminUser), default)).StudentId,
            Is.EqualTo(Student)
        );
        // A learner profile bound to no active account is itself an unresolved identity.
        Activity.Bindings[Student] = new("Student", Student, Other, false);
        Assert.That(
            Expect
                .ThrowsBusinessAsync(async () =>
                    await SchedulingAuthority.SnapshotAsync(new(input, AdminUser), default)
                )
                .Reason.Code,
            Is.EqualTo("IDENTITY_UNRESOLVED")
        );
    }

    [Test]
    public async Task Deterministic_Scheduling_rejection_does_not_apply_School_changes()
    {
        Client.RejectPrepare = true;
        Activity.Bindings[Student] = new("Student", Student, Target, true);
        var operation = Guid.NewGuid();
        Expect.ThrowsBusinessAsync(async () =>
            await Changes.ChangeAsync(
                School,
                operation,
                new("CreateEnrollment", School, StudentId: Student, Category: "B"),
                Admin,
                default
            )
        );
        Assert.That(Store.Rows.OfType<StudentEnrollment>(), Is.Empty);
        Assert.That((await Changes.OutcomeAsync(School, operation, Admin, default)).State, Is.EqualTo("Aborted"));
    }

    [Test]
    public async Task Operator_abort_of_unknown_prepare_requires_ack_and_keeps_its_audited_reason()
    {
        Activity.Bindings[Student] = new("Student", Student, Target, true);
        Client.FailPrepare = true;
        var operation = Guid.NewGuid();
        Expect.ThrowsBusinessAsync(async () =>
            await Changes.ChangeAsync(
                School,
                operation,
                new("CreateEnrollment", School, StudentId: Student, Category: "B"),
                Admin,
                default
            )
        );
        Client.FailFinish = true;
        Expect.ThrowsBusinessAsync(async () =>
            await Coordination.AbortAsync(School, operation, "Operator verified no local commit", Admin, default)
        );
        Assert.That((await Changes.OutcomeAsync(School, operation, Admin, default)).State, Is.EqualTo("AbortPending"));
        Assert.That((await Changes.DecisionAsync(School, operation, default)).State, Is.EqualTo("Aborted"));
        Client.FailFinish = false;
        var result = await Coordination.ResumeAsync(School, operation, default);
        Assert.That(result.State, Is.EqualTo("Aborted"));
        Assert.That(result.SchoolRevision, Is.EqualTo(1));
        Assert.That(Store.Rows.OfType<StudentEnrollment>(), Is.Empty);
        Assert.That(
            Store.Rows.OfType<SchoolOperation>().Single(x => x.CommandName == "AbortCoordination").Reason,
            Is.EqualTo("Operator verified no local commit")
        );
    }

    [
        TestCase("SchoolStatus"),
        TestCase("BranchStatus"),
        TestCase("EndMembership"),
        TestCase("AssignTeacher"),
        TestCase("EndEnrollment")
    ]
    public async Task Eligibility_changes_advance_the_School_revision_under_one_operation(string kind)
    {
        var target = School;
        SchoolChangeCommand command;
        switch (kind)
        {
            case "BranchStatus":
                target = Guid.NewGuid();
                Store.Rows.Add(
                    new Branch
                    {
                        LastOperationId = Guid.NewGuid(),
                        SchoolId = School,
                        BranchId = target,
                        Status = SchoolStatus.Active,
                        Revision = 1,
                        Name = "Branch",
                    }
                );
                command = new(kind, target, 1, Status: "Inactive");
                break;
            case "EndMembership":
                target = Member(Target, SchoolRole.Teacher).MembershipId;
                command = new(kind, target, 1);
                break;
            case "AssignTeacher":
                Member(Target, SchoolRole.Teacher);
                Activity.Bindings[Teacher] = new("Teacher", Teacher, Target, true);
                target = Group;
                Store.Rows.Add(
                    new TrainingGroup
                    {
                        LastOperationId = Guid.NewGuid(),
                        SchoolId = School,
                        GroupId = Group,
                        Name = "G",
                        Revision = 1,
                        MembershipRevision = 1,
                        StartedAt = Clock.Now,
                    }
                );
                command = new(kind, target, 1, TeacherId: Teacher);
                break;
            case "EndEnrollment":
                target = Enrollment;
                Store.Rows.Add(
                    new StudentEnrollment
                    {
                        LastOperationId = Guid.NewGuid(),
                        SchoolId = School,
                        EnrollmentId = Enrollment,
                        StudentId = Student,
                        CategoryCode = "B",
                        Status = EnrollmentStatus.Active,
                        Revision = 1,
                        StartedAt = Clock.Now.AddDays(-1),
                    }
                );
                command = new(kind, target, 1, Status: "Withdrawn");
                break;
            default:
                command = new(kind, target, 1, Status: "Inactive");
                break;
        }
        var result = await Changes.ChangeAsync(School, Guid.NewGuid(), command, Admin, default);
        Assert.That(result.State, Is.EqualTo("Committed"));
        Assert.That(Store.Rows.OfType<School>().Single().Revision, Is.EqualTo(2));
        // The documented integration facts are queued with the change, in the same transaction.
        var facts = Store.Rows.OfType<SchoolLearningOutbox>().ToArray();
        if (kind == "EndMembership")
        {
            var ended = facts.Single(x => x.EventType == "SchoolMembershipEnded");
            Assert.That(ended.AggregateId, Is.EqualTo(target));
            Assert.That(
                ended.Payload,
                Does.Contain(Target.ToString("D")).And.Contain("\"role\":\"Teacher\"").And.Contain("endedAt")
            );
        }
        if (kind == "AssignTeacher")
        {
            var teacher = facts.Single(x => x.EventType == "TeacherAssignedToGroup");
            Assert.That(teacher.AggregateId, Is.EqualTo(Group));
            Assert.That(teacher.Payload, Does.Contain(Teacher.ToString("D")).And.Contain("assignedAt"));
        }
        Assert.That(
            facts.Count(x => x.EventType is "SchoolMembershipEnded" or "TeacherAssignedToGroup"),
            Is.EqualTo(kind is "EndMembership" or "AssignTeacher" ? 1 : 0)
        );
    }
}
