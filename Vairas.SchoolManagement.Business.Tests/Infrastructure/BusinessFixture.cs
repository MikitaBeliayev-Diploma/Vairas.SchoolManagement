namespace Vairas.SchoolManagement.Business.Tests.Infrastructure;

public abstract class BusinessFixture
{
    protected TestClock Clock = null!;
    protected TestDatabase Store = null!;
    protected TestActivity Activity = null!;
    protected SchoolAccessOptions Access = null!;
    protected SchoolService Schools => Create<SchoolService>();
    protected BranchService Branches => Create<BranchService>();
    protected TrainingGroupService Groups => Create<TrainingGroupService>();
    protected SchoolDirectoryService People => Create<SchoolDirectoryService>();
    protected EnrollmentService Enrollments => Create<EnrollmentService>();
    protected PlanningInputsService PlanningInputs => Create<PlanningInputsService>();
    protected InvitationService Invitations => Create<InvitationService>();
    protected InvitationAcceptanceService Acceptance => Create<InvitationAcceptanceService>();
    protected SchoolProvisioningService Provisioning => Create<SchoolProvisioningService>();
    protected MembershipReviewService Reviews => Create<MembershipReviewService>();
    protected UserDeactivationService Deactivation => Create<UserDeactivationService>();
    protected VehicleAuthorityService VehicleAuthority => Create<VehicleAuthorityService>();
    protected SchedulingEligibilityService Eligibility => Create<SchedulingEligibilityService>();
    protected Guid School,
        AdminUser,
        Target,
        Other,
        Student,
        Teacher,
        Group,
        Enrollment;
    protected SchoolActor Admin => Actor(AdminUser);

    /// <summary>A service on the doubles of this test. Services keep no state, so each use builds a new one.</summary>
    protected TService Create<TService>()
    {
        return Store.Create<TService>(Activity, Access, Clock);
    }

    protected SchoolActor Actor(Guid user)
    {
        return new(user, Student, Teacher, Guid.NewGuid(), Clock.Now.AddSeconds(30));
    }

    [SetUp]
    public void Setup()
    {
        Clock = new();
        Store = new(Clock);
        Activity = new();
        Access = new();
        School = Guid.NewGuid();
        AdminUser = Guid.NewGuid();
        Target = Guid.NewGuid();
        Other = Guid.NewGuid();
        Student = Guid.NewGuid();
        Teacher = Guid.NewGuid();
        Group = Guid.NewGuid();
        Enrollment = Guid.NewGuid();
        Store.Rows.Add(
            new School
            {
                SchoolId = School,
                Name = "School",
                Status = SchoolStatus.Active,
                Revision = 1,
                CreatedAt = Clock.Now,
                UpdatedAt = Clock.Now,
            }
        );
        Member(AdminUser, SchoolRole.Administrator);
    }

    protected SchoolMembership Member(Guid user, SchoolRole role)
    {
        return Member(user, role, Guid.NewGuid());
    }

    protected SchoolMembership Member(Guid user, SchoolRole role, Guid membershipId)
    {
        var m = new SchoolMembership
        {
            LastOperationId = Guid.NewGuid(),
            SchoolId = School,
            MembershipId = membershipId,
            UserId = user,
            Role = role,
            StartedAt = Clock.Now.AddDays(-1),
            Revision = 1,
        };
        Store.Rows.Add(m);
        return m;
    }

    protected StudentEnrollment Enroll(Guid? student = null)
    {
        var e = new StudentEnrollment
        {
            LastOperationId = Guid.NewGuid(),
            SchoolId = School,
            EnrollmentId = Enrollment,
            StudentId = student ?? Student,
            CategoryCode = "B",
            Status = EnrollmentStatus.Active,
            Revision = 1,
            StartedAt = Clock.Now.AddDays(-1),
            StatusChangedAt = Clock.Now.AddDays(-1),
        };
        Store.Rows.Add(e);
        return e;
    }

    protected TrainingGroup TrainingGroup()
    {
        var g = new TrainingGroup
        {
            LastOperationId = Guid.NewGuid(),
            SchoolId = School,
            GroupId = Group,
            Name = "Group",
            StartedAt = Clock.Now.AddDays(-1),
            Revision = 1,
            MembershipRevision = 1,
        };
        Store.Rows.Add(g);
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
        return g;
    }

    protected Task<MutationDto<InvitationDto>> Issue(SchoolRole role = SchoolRole.Teacher, Guid? operation = null)
    {
        return Invitations.IssueAsync(
            School,
            operation ?? Guid.NewGuid(),
            new(Target, role, role == SchoolRole.Student ? "B" : null),
            Admin,
            default
        );
    }

    protected static VairasBaseException Error(TestDelegate action, string code)
    {
        var e = Expect.ThrowsBusiness(() => action())!;
        Assert.That(e.Reason.Code, Is.EqualTo(code));
        return e;
    }

    protected static VairasBaseException Error(AsyncTestDelegate action, string code)
    {
        var e = Expect.ThrowsBusinessAsync(() => action())!;
        Assert.That(e.Reason.Code, Is.EqualTo(code));
        return e;
    }
}
