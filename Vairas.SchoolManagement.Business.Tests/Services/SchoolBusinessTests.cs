namespace Vairas.SchoolManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class SchoolBusinessTests : BusinessFixture
{
    [Test]
    public async Task School_authority_is_local_and_foreign_school_is_not_visible()
    {
        Assert.That((await Schools.GetSchoolAsync(School, Admin, default)).Name, Is.EqualTo("School"));
        Error(async () => await Schools.GetSchoolAsync(Guid.NewGuid(), Admin, default), "NOT_FOUND");
        Error(async () => await Schools.GetSchoolAsync(School, Actor(Target), default), "NOT_FOUND");
        Access.PlatformOperatorUserIds = [Target];
        Assert.That((await Schools.GetSchoolAsync(School, Actor(Target), default)).SchoolId, Is.EqualTo(School));
    }

    [Test]
    public void Global_profile_and_ended_membership_grant_nothing()
    {
        var m = Member(Target, SchoolRole.Teacher);
        m.EndedAt = Clock.Now;
        Error(async () => await Schools.GetSchoolAsync(School, Actor(Target), default), "NOT_FOUND");
    }

    [Test]
    public void Inactive_school_and_expired_admission_deny()
    {
        Store.Rows.OfType<School>().Single().Status = SchoolStatus.Inactive;
        Error(async () => await Schools.GetSchoolAsync(School, Admin, default), "ACCESS_DENIED");
        Error(
            async () => await Schools.GetSchoolAsync(School, Admin with { ValidUntil = Clock.Now }, default),
            "DEPENDENCY_UNAVAILABLE"
        );
    }

    [Test]
    public void Lock_wait_cannot_extend_admission()
    {
        var actor = Admin;
        Store.OnOpen = () => Clock.Now = Clock.Now.AddSeconds(31);
        Error(async () => await Schools.GetSchoolAsync(School, actor, default), "DEPENDENCY_UNAVAILABLE");
    }

    [Test]
    public async Task Rename_checks_revision_replays_and_conflicts()
    {
        var op = Guid.NewGuid();
        var r = new RenameSchoolCommand(1, " New school ");
        Assert.That((await Schools.RenameSchoolAsync(School, op, r, Admin, default)).Resource.Revision, Is.EqualTo(2));
        Assert.That((await Schools.RenameSchoolAsync(School, op, r, Admin, default)).Replayed, Is.True);
        Error(
            async () => await Schools.RenameSchoolAsync(School, op, new(1, "Changed"), Admin, default),
            "OPERATION_KEY_REUSE"
        );
        Error(
            async () => await Schools.RenameSchoolAsync(School, Guid.NewGuid(), r, Admin, default),
            "REVISION_CONFLICT"
        );
    }

    [Test]
    public async Task Branch_lifecycle_normalization_and_replay()
    {
        var op = Guid.NewGuid();
        var request = new SaveBranchCommand(" Branch ", " Address ", " City ", " Code ", "lt");
        var created = await Branches.SaveBranchAsync(School, null, op, request, null, Admin, default);
        Assert.That(created.Resource.CountryCode, Is.EqualTo("LT"));
        Assert.That(
            (await Branches.SaveBranchAsync(School, null, op, request, null, Admin, default)).Resource.BranchId,
            Is.EqualTo(created.Resource.BranchId)
        );
        Assert.That((await Branches.BranchesAsync(School, Admin, default)).Count, Is.EqualTo(1));
        Assert.That(
            (await Branches.BranchAsync(School, created.Resource.BranchId, Admin, default)).Name,
            Is.EqualTo("Branch")
        );
        var update = Guid.NewGuid();
        var next = request with { Name = "Renamed" };
        Assert.That(
            (await Branches.SaveBranchAsync(School, created.Resource.BranchId, update, next, 1, Admin, default))
                .Resource
                .Revision,
            Is.EqualTo(2)
        );
        Assert.That(
            (
                await Branches.SaveBranchAsync(School, created.Resource.BranchId, update, next, 1, Admin, default)
            ).Replayed,
            Is.True
        );
        Error(
            async () =>
                await Branches.SaveBranchAsync(
                    School,
                    created.Resource.BranchId,
                    Guid.NewGuid(),
                    next,
                    1,
                    Admin,
                    default
                ),
            "REVISION_CONFLICT"
        );
        Error(async () => await Branches.BranchAsync(School, Guid.NewGuid(), Admin, default), "NOT_FOUND");
        Error(
            async () => await Branches.SaveBranchAsync(School, Guid.NewGuid(), Guid.NewGuid(), next, 1, Admin, default),
            "NOT_FOUND"
        );
    }

    [TestCase("L")]
    [TestCase("123")]
    [TestCase("11")]
    public void Invalid_country_never_commits(string country)
    {
        Error(
            async () =>
                await Branches.SaveBranchAsync(
                    School,
                    null,
                    Guid.NewGuid(),
                    new("Branch", null, null, null, country),
                    null,
                    Admin,
                    default
                ),
            "VALIDATION_FAILED"
        );
        Assert.That(Store.Commits, Is.Zero);
    }

    [Test]
    public async Task Empty_group_has_retained_empty_basis_and_name_updates_only()
    {
        var op = Guid.NewGuid();
        var request = new SaveGroupCommand("Group");
        var created = await Groups.SaveGroupAsync(School, null, op, request, null, Admin, default);
        var id = created.Resource.GroupId;
        Assert.That(Store.Rows.OfType<GroupRosterRevision>().Single().MembershipRevision, Is.EqualTo(1));
        Assert.That(
            (await Groups.SaveGroupAsync(School, null, op, request, null, Admin, default)).Resource.GroupId,
            Is.EqualTo(id)
        );
        Assert.That((await Groups.GroupsAsync(School, Admin, default)).Count, Is.EqualTo(1));
        Assert.That((await Groups.GroupAsync(School, id, Admin, default)).Name, Is.EqualTo("Group"));
        var update = Guid.NewGuid();
        var renamed = new SaveGroupCommand("Renamed");
        Assert.That(
            (await Groups.SaveGroupAsync(School, id, update, renamed, 1, Admin, default)).Resource.Revision,
            Is.EqualTo(2)
        );
        Assert.That((await Groups.SaveGroupAsync(School, id, update, renamed, 1, Admin, default)).Replayed, Is.True);
        Error(
            async () => await Groups.SaveGroupAsync(School, id, Guid.NewGuid(), renamed, 1, Admin, default),
            "REVISION_CONFLICT"
        );
        Error(
            async () =>
                await Groups.SaveGroupAsync(
                    School,
                    id,
                    Guid.NewGuid(),
                    renamed with
                    {
                        CategoryCode = "B",
                    },
                    2,
                    Admin,
                    default
                ),
            "ACTIVATION_INTEGRATION_NOT_READY"
        );
    }

    [Test]
    public void Group_rejects_foreign_branch_and_missing_resources()
    {
        Error(
            async () =>
                await Groups.SaveGroupAsync(
                    School,
                    null,
                    Guid.NewGuid(),
                    new("Group", Guid.NewGuid()),
                    null,
                    Admin,
                    default
                ),
            "NOT_FOUND"
        );
        Error(
            async () =>
                await Groups.SaveGroupAsync(School, Guid.NewGuid(), Guid.NewGuid(), new("Group"), 1, Admin, default),
            "NOT_FOUND"
        );
        Error(async () => await Groups.GroupAsync(School, Guid.NewGuid(), Admin, default), "NOT_FOUND");
    }

    [Test]
    public async Task Teacher_and_student_read_only_their_assigned_groups()
    {
        TrainingGroup();
        Enroll();
        Member(Target, SchoolRole.Teacher);
        Member(Other, SchoolRole.Student);
        Assert.That(await Groups.GroupsAsync(School, Actor(Target), default), Is.Empty);
        Error(async () => await Groups.GroupAsync(School, Group, Actor(Target), default), "NOT_FOUND");
        Store.Rows.Add(
            new TeacherGroupAssignment
            {
                AssignmentId = Guid.NewGuid(),
                LastOperationId = Guid.NewGuid(),
                SchoolId = School,
                GroupId = Group,
                TeacherId = Teacher,
                AssignedAt = Clock.Now.AddDays(-1),
            }
        );
        Assert.That((await Groups.GroupsAsync(School, Actor(Target), default)).Count, Is.EqualTo(1));
        Store.Rows.Add(
            new StudentGroupMembership
            {
                AssociationProgramVersionId = Guid.NewGuid(),
                LastOperationId = Guid.NewGuid(),
                MembershipId = Guid.NewGuid(),
                SchoolId = School,
                GroupId = Group,
                EnrollmentId = Enrollment,
                JoinedAt = Clock.Now.AddDays(-1),
            }
        );
        Assert.That(
            (await Groups.GroupsAsync(School, Actor(Other) with { TeacherId = null }, default)).Count,
            Is.EqualTo(1)
        );
    }

    [Test]
    public async Task Enrollment_reads_keep_identity_and_tenant_boundaries()
    {
        Enroll();
        Member(Target, SchoolRole.Student);
        Member(Other, SchoolRole.Teacher);
        TrainingGroup();
        Assert.That(
            (await Enrollments.EnrollmentAsync(School, Enrollment, Actor(Target), default)).StudentId,
            Is.EqualTo(Student)
        );
        Assert.That(
            (await Enrollments.EnrollmentAsync(School, Enrollment, Admin, default)).EnrollmentId,
            Is.EqualTo(Enrollment)
        );
        var teacher = Actor(Other) with { StudentId = null };
        Error(async () => await Enrollments.EnrollmentAsync(School, Enrollment, teacher, default), "NOT_FOUND");
        Store.Rows.Add(
            new TeacherGroupAssignment
            {
                AssignmentId = Guid.NewGuid(),
                LastOperationId = Guid.NewGuid(),
                SchoolId = School,
                GroupId = Group,
                TeacherId = Teacher,
                AssignedAt = Clock.Now.AddDays(-1),
            }
        );
        Store.Rows.Add(
            new StudentGroupMembership
            {
                AssociationProgramVersionId = Guid.NewGuid(),
                LastOperationId = Guid.NewGuid(),
                MembershipId = Guid.NewGuid(),
                SchoolId = School,
                GroupId = Group,
                EnrollmentId = Enrollment,
                JoinedAt = Clock.Now.AddDays(-1),
            }
        );
        Assert.That((await Enrollments.EnrollmentAsync(School, Enrollment, teacher, default)).Version, Is.EqualTo(1));
        Assert.That((await Enrollments.MyEnrollmentsAsync(Actor(Target), default)).Count, Is.EqualTo(1));
        Assert.That(await Enrollments.MyEnrollmentsAsync(Actor(Target) with { StudentId = null }, default), Is.Empty);
        Error(async () => await Enrollments.EnrollmentAsync(School, Guid.NewGuid(), Admin, default), "NOT_FOUND");
    }

    [Test]
    public async Task Membership_directory_is_admin_only_and_planning_is_not_faked()
    {
        Member(Target, SchoolRole.Student);
        Assert.That((await People.MembershipsAsync(School, Admin, default)).Count, Is.EqualTo(2));
        Error(async () => await People.MembershipsAsync(School, Actor(Target), default), "NOT_FOUND");
        var p = await PlanningInputs.PlanningAsync(School, Admin, default);
        Assert.That(p.Complete, Is.False);
        Assert.That(p.MissingItems, Does.Contain("TrainingGroups"));
        Enroll();
        TrainingGroup();
        p = await PlanningInputs.PlanningAsync(School, Admin, default);
        Assert.That(p.MissingItems, Does.Not.Contain("ActiveEnrollments"));
        // AC-007: the read names only gaps School established; it invents no placeholder for the checks of other owners,
        // which are kept with each draft.
        Assert.That(
            p.MissingItems,
            Has.None.EqualTo("DraftSpecificSchedulingValidation").And.None.EqualTo("LearningRequirementValidation")
        );
        Assert.That(
            p.Complete,
            Is.EqualTo(p.MissingItems.Count == 0 && p.Enrollments!.All(x => x.MissingItems.Count == 0))
        );
    }

    [TestCase("School")]
    [TestCase("Branch")]
    [TestCase("Group")]
    [TestCase("Enrollment")]
    [TestCase("Membership")]
    [TestCase("NewEnrollment")]
    public void Missing_gate_changes_no_business_rows(string kind)
    {
        Enroll();
        TrainingGroup();
        var member = Store.Rows.OfType<SchoolMembership>().First();
        var branch = new Branch
        {
            LastOperationId = Guid.NewGuid(),
            SchoolId = School,
            BranchId = Guid.NewGuid(),
        };
        Store.Rows.Add(branch);
        var id = kind switch
        {
            "Group" => Group,
            "Enrollment" => Enrollment,
            "Membership" => member.MembershipId,
            "Branch" => branch.BranchId,
            _ => School,
        };
        var count = Store.Rows.Count;
        Error(
            async () => await Schools.RejectActivationAsync(School, kind, id, Guid.NewGuid(), 1, Admin, default),
            "ACTIVATION_INTEGRATION_NOT_READY"
        );
        Assert.That(Store.Rows.Count, Is.EqualTo(count));
        Assert.That(Store.Commits, Is.Zero);
    }

    [Test]
    public void Gate_rejection_still_hides_missing_targets()
    {
        Error(
            async () =>
                await Schools.RejectActivationAsync(
                    School,
                    "Enrollment",
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    1,
                    Admin,
                    default
                ),
            "NOT_FOUND"
        );
    }

    [Test]
    public async Task Same_operation_UUID_is_independent_between_schools()
    {
        var first = School;
        var second = Guid.NewGuid();
        Store.Rows.Add(
            new School
            {
                SchoolId = second,
                Name = "Other",
                Status = SchoolStatus.Active,
            }
        );
        Access.PlatformOperatorUserIds = [AdminUser];
        var op = Guid.NewGuid();
        await Branches.SaveBranchAsync(first, null, op, new("First"), null, Admin, default);
        await Branches.SaveBranchAsync(second, null, op, new("Second"), null, Admin, default);
        Assert.That(Store.Rows.OfType<SchoolOperation>().Count(), Is.EqualTo(2));
    }
}
