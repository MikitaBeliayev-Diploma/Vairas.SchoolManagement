namespace Vairas.SchoolManagement.Business.Tests.Infrastructure;

/// <summary>
/// The database of the unit tests: rows in memory behind Moq doubles of the repositories and of the unit of work.
/// A transaction works on its own copy of the rows and sees only the rows of its school; a commit makes the copy the
/// stored state, anything else is dropped. Only one transaction is open at a time, as on the real database context.
/// </summary>
public sealed class TestDatabase
{
    private readonly TestClock clock;
    private readonly Mock<IUnitOfWork> unitOfWork = new(MockBehavior.Strict);
    private readonly Mock<ISchoolRepository> schoolRepository = new(MockBehavior.Strict);
    private readonly Mock<IMembershipRepository> membershipRepository = new(MockBehavior.Strict);
    private readonly Mock<IMembershipReviewRepository> membershipReviewRepository = new(MockBehavior.Strict);
    private readonly Mock<IEnrollmentRepository> enrollmentRepository = new(MockBehavior.Strict);
    private readonly Mock<ITrainingGroupRepository> trainingGroupRepository = new(MockBehavior.Strict);
    private readonly Mock<IInvitationRepository> invitationRepository = new(MockBehavior.Strict);
    private readonly Mock<IOperationRepository> operationRepository = new(MockBehavior.Strict);
    private readonly Mock<IIntegrationInboxRepository> integrationInboxRepository = new(MockBehavior.Strict);
    private readonly Mock<ILearningOutboxRepository> learningOutboxRepository = new(MockBehavior.Strict);

    /// <summary>The rows of the open transaction; none outside one.</summary>
    private List<object>? current;
    private Guid school;

    /// <summary>The committed rows of every school.</summary>
    public List<object> Rows { get; set; } = [];

    /// <summary>The pages of invitations the service asked for: the school, the size asked and the size returned.</summary>
    public List<(Guid School, int Take, int Returned)> InvitationPages { get; } = [];
    public int Commits { get; private set; }

    /// <summary>For a test that calls a step of a change directly and has to open the transaction the step runs in.</summary>
    public IUnitOfWork UnitOfWork => unitOfWork.Object;

    /// <summary>Runs when a transaction is opened, before it reads anything.</summary>
    public Action? OnOpen { get; set; }

    public TestDatabase(TestClock clock)
    {
        this.clock = clock;
        SetUpUnitOfWork();
        SetUpSchoolRepository();
        SetUpMembershipRepository();
        SetUpMembershipReviewRepository();
        SetUpEnrollmentRepository();
        SetUpTrainingGroupRepository();
        SetUpInvitationRepository();
        SetUpOperationRepository();
        SetUpIntegrationInboxRepository();
        SetUpLearningOutboxRepository();
    }

    /// <summary>
    /// Builds a service on these doubles, together with the services it works with. Whatever else they need is passed
    /// in: the activity of users, the access options, the clock and, where a test has them, the clients of the
    /// neighbours. Without a Scheduling client the coordination with Scheduling is off.
    /// </summary>
    public TService Create<TService>(params object[] dependencies)
    {
        var services = new ServiceCollection();
        services.AddBusiness();
        services.AddSingleton(unitOfWork.Object);
        services.AddSingleton(schoolRepository.Object);
        services.AddSingleton(membershipRepository.Object);
        services.AddSingleton(membershipReviewRepository.Object);
        services.AddSingleton(enrollmentRepository.Object);
        services.AddSingleton(trainingGroupRepository.Object);
        services.AddSingleton(invitationRepository.Object);
        services.AddSingleton(operationRepository.Object);
        services.AddSingleton(integrationInboxRepository.Object);
        services.AddSingleton(learningOutboxRepository.Object);
        foreach (var dependency in dependencies)
        {
            _ = dependency switch
            {
                TestActivity activity => services.AddSingleton(activity.Object),
                TestScheduling scheduling => services.AddSingleton(scheduling.Object),
                IUserActivity activity => services.AddSingleton(activity),
                SchoolAccessOptions access => services.AddSingleton(access),
                TimeProvider time => services.AddSingleton(time),
                ISchoolSchedulingClient scheduling => services.AddSingleton(scheduling),
                ILearningCompletionClient learning => services.AddSingleton(learning),
                _ => throw new ArgumentException($"{dependency.GetType().Name} is not a dependency of the services."),
            };
        }

        if (!dependencies.Any(x => x is ISchoolSchedulingClient or TestScheduling))
        {
            services.AddSingleton(Mock.Of<ISchoolSchedulingClient>(x => x.Enabled == false));
        }

        return ActivatorUtilities.CreateInstance<TService>(services.BuildServiceProvider());
    }

    private List<object> Current =>
        current ?? throw new InvalidOperationException("The rows of a school are read inside a transaction.");

    private IEnumerable<T> Of<T>()
        where T : class, ISchoolRow
    {
        return Current.OfType<T>().Where(x => x.SchoolId == school);
    }

    private static Task<T?> One<T>(IEnumerable<T> rows)
        where T : class
    {
        return Task.FromResult(rows.SingleOrDefault());
    }

    private static Task<IReadOnlyList<T>> List<T>(IEnumerable<T> rows)
    {
        return Task.FromResult<IReadOnlyList<T>>(rows.ToArray());
    }

    private static object Copy(object row)
    {
        return JsonSerializer.Deserialize(JsonSerializer.Serialize(row, row.GetType()), row.GetType())!;
    }

    private Task<IUnitOfWorkTransaction> Begin(Guid schoolId)
    {
        if (current is not null)
        {
            throw new InvalidOperationException("A transaction is already open.");
        }

        OnOpen?.Invoke();
        current = Rows.Select(Copy).ToList();
        school = schoolId;
        var transaction = new Mock<IUnitOfWorkTransaction>(MockBehavior.Strict);
        transaction
            .Setup(x => x.CommitAsync(It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                Rows = Current;
                Commits++;
                return Task.CompletedTask;
            });
        transaction
            .Setup(x => x.DisposeAsync())
            .Returns(() =>
            {
                current = null;
                return ValueTask.CompletedTask;
            });
        return Task.FromResult(transaction.Object);
    }

    private void SetUpUnitOfWork()
    {
        unitOfWork
            .Setup(x => x.BeginTransactionAsync(It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Returns((Guid schoolId, bool _, CancellationToken _) => Begin(schoolId));
        unitOfWork
            .Setup(x => x.BeginSharedTransactionAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Returns((bool _, CancellationToken _) => Begin(Guid.Empty));
        unitOfWork.Setup(x => x.NowAsync(It.IsAny<CancellationToken>())).Returns(() => Task.FromResult(clock.Now));
    }

    private void SetUpSchoolRepository()
    {
        schoolRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid schoolId, CancellationToken _) => One(Current.OfType<School>().Where(x => x.SchoolId == schoolId))
            );
        schoolRepository
            .Setup(x => x.FindActiveAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid schoolId, CancellationToken _) =>
                    One(Current.OfType<School>().Where(x => x.SchoolId == schoolId && x.Status == SchoolStatus.Active))
            );
        schoolRepository
            .Setup(x => x.FindBranchAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid branchId, CancellationToken _) => One(Of<Branch>().Where(x => x.BranchId == branchId)));
        schoolRepository
            .Setup(x => x.FindActiveBranchAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid branchId, CancellationToken _) =>
                    One(Of<Branch>().Where(x => x.BranchId == branchId && x.Status == SchoolStatus.Active))
            );
        schoolRepository
            .Setup(x => x.ListBranchesAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken _) => List(Of<Branch>()));
        schoolRepository
            .Setup(x => x.ListIdsOfUserAsync(It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid userId, Guid? studentId, CancellationToken _) =>
                    List(
                        Rows.OfType<SchoolInvitation>()
                            .Where(x => x.TargetUserId == userId)
                            .Select(x => x.SchoolId)
                            .Concat(
                                Rows.OfType<SchoolMembership>().Where(x => x.UserId == userId).Select(x => x.SchoolId)
                            )
                            .Concat(
                                Rows.OfType<StudentEnrollment>()
                                    .Where(x => x.StudentId == studentId)
                                    .Select(x => x.SchoolId)
                            )
                            .Distinct()
                    )
            );
        schoolRepository.Setup(x => x.Add(It.IsAny<Branch>())).Callback((Branch row) => Current.Add(row));
    }

    private void SetUpMembershipRepository()
    {
        membershipRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid membershipId, CancellationToken _) =>
                    One(Of<SchoolMembership>().Where(x => x.MembershipId == membershipId))
            );
        membershipRepository
            .Setup(x => x.ListAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken _) => List(Of<SchoolMembership>()));
        membershipRepository
            .Setup(x => x.ListInRoleAsync(It.IsAny<SchoolRole>(), It.IsAny<CancellationToken>()))
            .Returns((SchoolRole role, CancellationToken _) => List(Of<SchoolMembership>().Where(x => x.Role == role)));
        membershipRepository
            .Setup(x => x.ListOfUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid userId, CancellationToken _) => List(Of<SchoolMembership>().Where(x => x.UserId == userId)));
        membershipRepository
            .Setup(x =>
                x.ListOfUserInRoleAsync(It.IsAny<Guid>(), It.IsAny<SchoolRole>(), It.IsAny<CancellationToken>())
            )
            .Returns(
                (Guid userId, SchoolRole role, CancellationToken _) =>
                    List(Of<SchoolMembership>().Where(x => x.UserId == userId && x.Role == role))
            );
        membershipRepository
            .Setup(x => x.FindGrantAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid grantId, CancellationToken _) =>
                    One(Of<MembershipPermissionGrant>().Where(x => x.GrantId == grantId))
            );
        membershipRepository
            .Setup(x => x.FindOpenGrantAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid grantId, CancellationToken _) =>
                    One(Of<MembershipPermissionGrant>().Where(x => x.GrantId == grantId && x.EndedAt == null))
            );
        membershipRepository
            .Setup(x => x.ListGrantsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .Returns(
                (IReadOnlyCollection<Guid> membershipIds, CancellationToken _) =>
                    List(Of<MembershipPermissionGrant>().Where(x => membershipIds.Contains(x.MembershipId)))
            );
        membershipRepository
            .Setup(x =>
                x.ListGrantsOfPermissionAsync(
                    It.IsAny<IReadOnlyCollection<Guid>>(),
                    It.IsAny<Permission>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (IReadOnlyCollection<Guid> membershipIds, Permission permission, CancellationToken _) =>
                    List(
                        Of<MembershipPermissionGrant>()
                            .Where(x => membershipIds.Contains(x.MembershipId) && x.Permission == permission)
                    )
            );
        membershipRepository
            .Setup(x => x.ListOpenGrantsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid membershipId, CancellationToken _) =>
                    List(
                        Of<MembershipPermissionGrant>().Where(x => x.MembershipId == membershipId && x.EndedAt == null)
                    )
            );
        membershipRepository
            .Setup(x => x.Add(It.IsAny<SchoolMembership>()))
            .Callback((SchoolMembership row) => Current.Add(row));
        membershipRepository
            .Setup(x => x.Add(It.IsAny<MembershipPermissionGrant>()))
            .Callback((MembershipPermissionGrant row) => Current.Add(row));
    }

    private void SetUpMembershipReviewRepository()
    {
        membershipReviewRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid reviewId, CancellationToken _) => One(Of<MembershipReview>().Where(x => x.ReviewId == reviewId))
            );
        membershipReviewRepository
            .Setup(x =>
                x.FindOfEnrollmentBySourceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())
            )
            .Returns(
                (Guid sourceEventId, Guid enrollmentId, CancellationToken _) =>
                    One(
                        Current
                            .OfType<MembershipReview>()
                            .Where(x =>
                                x.SourceEventId == sourceEventId
                                && x.TargetKind == "Enrollment"
                                && x.TargetId == enrollmentId
                            )
                    )
            );
        membershipReviewRepository
            .Setup(x => x.ListAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Returns(
                (bool includeResolved, CancellationToken _) =>
                    List(Of<MembershipReview>().Where(x => includeResolved || x.ResolvedAt == null))
            );
        membershipReviewRepository
            .Setup(x =>
                x.ListOpenOfEnrollmentsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())
            )
            .Returns(
                (IReadOnlyCollection<Guid> enrollmentIds, CancellationToken _) =>
                    List(
                        Of<MembershipReview>()
                            .Where(x =>
                                x.TargetKind == "Enrollment"
                                && enrollmentIds.Contains(x.TargetId)
                                && x.ResolvedAt == null
                            )
                    )
            );
        membershipReviewRepository
            .Setup(x => x.ListOpenOfEnrollmentAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid enrollmentId, CancellationToken _) =>
                    List(
                        Of<MembershipReview>()
                            .Where(x =>
                                x.TargetKind == "Enrollment" && x.TargetId == enrollmentId && x.ResolvedAt == null
                            )
                    )
            );
        membershipReviewRepository
            .Setup(x => x.ListBySourceEventAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid sourceEventId, CancellationToken _) =>
                    List(Current.OfType<MembershipReview>().Where(x => x.SourceEventId == sourceEventId))
            );
        membershipReviewRepository
            .Setup(x => x.Add(It.IsAny<MembershipReview>()))
            .Callback((MembershipReview row) => Current.Add(row));
    }

    private void SetUpEnrollmentRepository()
    {
        enrollmentRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid enrollmentId, CancellationToken _) =>
                    One(Of<StudentEnrollment>().Where(x => x.EnrollmentId == enrollmentId))
            );
        enrollmentRepository
            .Setup(x => x.ListAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken _) => List(Of<StudentEnrollment>()));
        enrollmentRepository
            .Setup(x => x.ListByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .Returns(
                (IReadOnlyCollection<Guid> enrollmentIds, CancellationToken _) =>
                    List(Of<StudentEnrollment>().Where(x => enrollmentIds.Contains(x.EnrollmentId)))
            );
        enrollmentRepository
            .Setup(x => x.ListActiveByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .Returns(
                (IReadOnlyCollection<Guid> enrollmentIds, CancellationToken _) =>
                    List(
                        Of<StudentEnrollment>()
                            .Where(x => enrollmentIds.Contains(x.EnrollmentId) && x.Status == EnrollmentStatus.Active)
                    )
            );
        enrollmentRepository
            .Setup(x => x.ListActiveAsync(It.IsAny<CancellationToken>()))
            .Returns(
                (CancellationToken _) => List(Of<StudentEnrollment>().Where(x => x.Status == EnrollmentStatus.Active))
            );
        enrollmentRepository
            .Setup(x => x.ListOfStudentAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid studentId, CancellationToken _) =>
                    List(Of<StudentEnrollment>().Where(x => x.StudentId == studentId))
            );
        enrollmentRepository
            .Setup(x => x.ListActiveOfStudentAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid studentId, CancellationToken _) =>
                    List(
                        Of<StudentEnrollment>()
                            .Where(x => x.StudentId == studentId && x.Status == EnrollmentStatus.Active)
                    )
            );
        enrollmentRepository
            .Setup(x =>
                x.ListActiveOfStudentInCategoryAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (Guid studentId, string categoryCode, CancellationToken _) =>
                    List(
                        Of<StudentEnrollment>()
                            .Where(x =>
                                x.StudentId == studentId
                                && x.CategoryCode == categoryCode
                                && x.Status == EnrollmentStatus.Active
                            )
                    )
            );
        enrollmentRepository
            .Setup(x => x.Add(It.IsAny<StudentEnrollment>()))
            .Callback((StudentEnrollment row) => Current.Add(row));
        enrollmentRepository
            .Setup(x => x.Add(It.IsAny<EnrollmentStatusHistory>()))
            .Callback((EnrollmentStatusHistory row) => Current.Add(row));
    }

    private void SetUpTrainingGroupRepository()
    {
        trainingGroupRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid groupId, CancellationToken _) => One(Of<TrainingGroup>().Where(x => x.GroupId == groupId)));
        trainingGroupRepository
            .Setup(x => x.FindOpenAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid groupId, CancellationToken _) =>
                    One(Of<TrainingGroup>().Where(x => x.GroupId == groupId && x.EndedAt == null))
            );
        trainingGroupRepository
            .Setup(x => x.ListAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken _) => List(Of<TrainingGroup>()));
        trainingGroupRepository
            .Setup(x => x.ListCurrentAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Returns(
                (DateTimeOffset now, CancellationToken _) =>
                    List(Of<TrainingGroup>().Where(x => x.StartedAt <= now && (x.EndedAt == null || x.EndedAt > now)))
            );
        trainingGroupRepository
            .Setup(x => x.ListAssociationsOfEnrollmentAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid enrollmentId, CancellationToken _) =>
                    List(Of<StudentGroupMembership>().Where(x => x.EnrollmentId == enrollmentId))
            );
        trainingGroupRepository
            .Setup(x => x.ListOpenAssociationsOfEnrollmentAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid enrollmentId, CancellationToken _) =>
                    List(Of<StudentGroupMembership>().Where(x => x.EnrollmentId == enrollmentId && x.LeftAt == null))
            );
        trainingGroupRepository
            .Setup(x =>
                x.ListAssociationsOfEnrollmentsAsync(
                    It.IsAny<IReadOnlyCollection<Guid>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (IReadOnlyCollection<Guid> enrollmentIds, CancellationToken _) =>
                    List(Of<StudentGroupMembership>().Where(x => enrollmentIds.Contains(x.EnrollmentId)))
            );
        trainingGroupRepository
            .Setup(x => x.ListAssociationsOfGroupAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid groupId, CancellationToken _) =>
                    List(Of<StudentGroupMembership>().Where(x => x.GroupId == groupId))
            );
        trainingGroupRepository
            .Setup(x =>
                x.ListAssociationsOfGroupAndEnrollmentsAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<IReadOnlyCollection<Guid>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (Guid groupId, IReadOnlyCollection<Guid> enrollmentIds, CancellationToken _) =>
                    List(
                        Of<StudentGroupMembership>()
                            .Where(x => x.GroupId == groupId && enrollmentIds.Contains(x.EnrollmentId))
                    )
            );
        trainingGroupRepository
            .Setup(x => x.ListOpenAssociationsAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid groupId, Guid enrollmentId, CancellationToken _) =>
                    List(
                        Of<StudentGroupMembership>()
                            .Where(x => x.GroupId == groupId && x.EnrollmentId == enrollmentId && x.LeftAt == null)
                    )
            );
        trainingGroupRepository
            .Setup(x => x.ListCurrentAssociationsAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Returns(
                (DateTimeOffset now, CancellationToken _) =>
                    List(
                        Of<StudentGroupMembership>()
                            .Where(x => x.JoinedAt <= now && (x.LeftAt == null || x.LeftAt > now))
                    )
            );
        trainingGroupRepository
            .Setup(x => x.ListTeacherAssignmentsAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken _) => List(Of<TeacherGroupAssignment>()));
        trainingGroupRepository
            .Setup(x => x.ListAssignmentsOfGroupAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid groupId, CancellationToken _) =>
                    List(Of<TeacherGroupAssignment>().Where(x => x.GroupId == groupId))
            );
        trainingGroupRepository
            .Setup(x => x.ListOpenAssignmentsOfGroupAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid groupId, CancellationToken _) =>
                    List(Of<TeacherGroupAssignment>().Where(x => x.GroupId == groupId && x.EndedAt == null))
            );
        trainingGroupRepository
            .Setup(x => x.ListAssignmentsOfTeacherAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid teacherId, CancellationToken _) =>
                    List(Of<TeacherGroupAssignment>().Where(x => x.TeacherId == teacherId))
            );
        trainingGroupRepository
            .Setup(x => x.ListOpenAssignmentsOfTeacherAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid teacherId, CancellationToken _) =>
                    List(Of<TeacherGroupAssignment>().Where(x => x.TeacherId == teacherId && x.EndedAt == null))
            );
        trainingGroupRepository
            .Setup(x =>
                x.ListAssignmentsOfTeacherInGroupAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (Guid groupId, Guid teacherId, CancellationToken _) =>
                    List(Of<TeacherGroupAssignment>().Where(x => x.GroupId == groupId && x.TeacherId == teacherId))
            );
        trainingGroupRepository
            .Setup(x =>
                x.ListAssignmentsOfTeacherInGroupsAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<IReadOnlyCollection<Guid>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (Guid teacherId, IReadOnlyCollection<Guid> groupIds, CancellationToken _) =>
                    List(
                        Of<TeacherGroupAssignment>()
                            .Where(x => x.TeacherId == teacherId && groupIds.Contains(x.GroupId))
                    )
            );
        trainingGroupRepository
            .Setup(x => x.FindRosterRevisionAsync(It.IsAny<Guid>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid groupId, long membershipRevision, CancellationToken _) =>
                    One(
                        Of<GroupRosterRevision>()
                            .Where(x => x.GroupId == groupId && x.MembershipRevision == membershipRevision)
                    )
            );
        trainingGroupRepository
            .Setup(x => x.ListRosterMembersAsync(It.IsAny<Guid>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid groupId, long membershipRevision, CancellationToken _) =>
                    List(
                        Of<GroupRosterMember>()
                            .Where(x => x.GroupId == groupId && x.MembershipRevision == membershipRevision)
                    )
            );
        trainingGroupRepository
            .Setup(x => x.Add(It.IsAny<TrainingGroup>()))
            .Callback((TrainingGroup row) => Current.Add(row));
        trainingGroupRepository
            .Setup(x => x.Add(It.IsAny<StudentGroupMembership>()))
            .Callback((StudentGroupMembership row) => Current.Add(row));
        trainingGroupRepository
            .Setup(x => x.Add(It.IsAny<TeacherGroupAssignment>()))
            .Callback((TeacherGroupAssignment row) => Current.Add(row));
        trainingGroupRepository
            .Setup(x => x.Add(It.IsAny<GroupRosterRevision>()))
            .Callback((GroupRosterRevision row) => Current.Add(row));
        trainingGroupRepository
            .Setup(x => x.Add(It.IsAny<GroupRosterMember>()))
            .Callback((GroupRosterMember row) => Current.Add(row));
    }

    private void SetUpInvitationRepository()
    {
        invitationRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid invitationId, CancellationToken _) =>
                    One(Of<SchoolInvitation>().Where(x => x.InvitationId == invitationId))
            );
        invitationRepository
            .Setup(x => x.FindOfTargetAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid invitationId, Guid targetUserId, CancellationToken _) =>
                    One(
                        Of<SchoolInvitation>()
                            .Where(x => x.InvitationId == invitationId && x.TargetUserId == targetUserId)
                    )
            );
        invitationRepository
            .Setup(x =>
                x.FindOfTargetInRoleAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<SchoolRole>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (Guid invitationId, Guid targetUserId, SchoolRole role, CancellationToken _) =>
                    One(
                        Of<SchoolInvitation>()
                            .Where(x =>
                                x.InvitationId == invitationId && x.TargetUserId == targetUserId && x.Role == role
                            )
                    )
            );
        invitationRepository
            .Setup(x => x.ListPageAsync(It.IsAny<int>(), It.IsAny<InvitationCursor?>(), It.IsAny<CancellationToken>()))
            .Returns(
                (int take, InvitationCursor? after, CancellationToken _) =>
                    List(
                        Of<SchoolInvitation>()
                            .Where(x =>
                                after is null
                                || x.CreatedAt > after.Created
                                || x.CreatedAt == after.Created && x.InvitationId.CompareTo(after.Id) > 0
                            )
                            .OrderBy(x => x.CreatedAt)
                            .ThenBy(x => x.InvitationId)
                            .Take(take)
                    )
            );
        invitationRepository
            .Setup(x =>
                x.ListPageOfTargetAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<int>(),
                    It.IsAny<InvitationCursor?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (Guid targetUserId, int take, InvitationCursor? after, CancellationToken _) =>
                {
                    var page = Of<SchoolInvitation>()
                        .Where(x => x.TargetUserId == targetUserId)
                        .Where(x =>
                            after is null
                            || x.CreatedAt > after.Created
                            || x.CreatedAt == after.Created
                                && (
                                    x.SchoolId.CompareTo(after.School) > 0
                                    || x.SchoolId == after.School && x.InvitationId.CompareTo(after.Id) > 0
                                )
                        )
                        .OrderBy(x => x.CreatedAt)
                        .ThenBy(x => x.SchoolId)
                        .ThenBy(x => x.InvitationId)
                        .Take(take)
                        .ToArray();
                    InvitationPages.Add((school, take, page.Length));
                    return List(page);
                }
            );
        invitationRepository
            .Setup(x => x.Add(It.IsAny<SchoolInvitation>()))
            .Callback((SchoolInvitation row) => Current.Add(row));
    }

    private void SetUpOperationRepository()
    {
        operationRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid operationId, CancellationToken _) =>
                    One(Of<SchoolOperation>().Where(x => x.OperationId == operationId))
            );
        operationRepository
            .Setup(x => x.ListByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .Returns(
                (IReadOnlyCollection<Guid> operationIds, CancellationToken _) =>
                    List(Of<SchoolOperation>().Where(x => operationIds.Contains(x.OperationId)))
            );
        operationRepository
            .Setup(x => x.ListPendingCoordinationAsync(It.IsAny<CancellationToken>()))
            .Returns(
                (CancellationToken _) =>
                    List(
                        Of<SchoolOperation>()
                            .Where(x =>
                                x.CoordinationRequired
                                && (
                                    x.Status == OperationStatus.Pending
                                    || x.Status == OperationStatus.ReconciliationPending
                                )
                            )
                    )
            );
        operationRepository
            .Setup(x => x.FindCoordinationAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid operationId, CancellationToken _) =>
                    One(Of<SchoolCoordination>().Where(x => x.OperationId == operationId))
            );
        operationRepository
            .Setup(x => x.FindAppliedCoordinationAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Returns(
                (long schoolRevision, CancellationToken _) =>
                    One(
                        Of<SchoolCoordination>()
                            .Where(x =>
                                x.AfterRevision == schoolRevision
                                && (x.State == "LocalApplied" || x.State == "Committed")
                            )
                    )
            );
        operationRepository
            .Setup(x => x.Add(It.IsAny<SchoolOperation>()))
            .Callback((SchoolOperation row) => Current.Add(row));
        operationRepository
            .Setup(x => x.Add(It.IsAny<SchoolCoordination>()))
            .Callback((SchoolCoordination row) => Current.Add(row));
    }

    private void SetUpIntegrationInboxRepository()
    {
        integrationInboxRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(
                (Guid eventId, CancellationToken _) =>
                    One(Current.OfType<SchoolIntegrationInbox>().Where(x => x.EventId == eventId))
            );
        integrationInboxRepository
            .Setup(x => x.Add(It.IsAny<SchoolIntegrationInbox>()))
            .Callback((SchoolIntegrationInbox row) => Current.Add(row));
    }

    private void SetUpLearningOutboxRepository()
    {
        learningOutboxRepository
            .Setup(x => x.Add(It.IsAny<SchoolLearningOutbox>()))
            .Callback((SchoolLearningOutbox row) => Current.Add(row));
    }
}
