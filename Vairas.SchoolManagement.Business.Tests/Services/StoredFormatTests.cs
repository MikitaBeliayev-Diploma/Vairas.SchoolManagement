namespace Vairas.SchoolManagement.Business.Tests.Services;

/// <summary>
/// What the service stores or hands out and reads back later: the fingerprint of a command, the saved command and
/// transition of a coordinated change, the payload of an event and the cursor of a page. A row written by one build is
/// read by the next, so the names and the order of these properties are fixed here, as literal JSON.
/// </summary>
[TestFixture, Category("Unit")]
public sealed class StoredFormatTests : BusinessFixture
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

    private static string Hash(string json)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private static string[] Names(string json)
    {
        return JsonDocument.Parse(json).RootElement.EnumerateObject().Select(x => x.Name).ToArray();
    }

    private string Fingerprint(Guid operation)
    {
        return Store.Rows.OfType<SchoolOperation>().Single(x => x.OperationId == operation).RequestFingerprint;
    }

    private string Command(string command, string id, string request)
    {
        return $$"""{"version":1,"command":"{{command}}","id":{{id}},"request":{{request}},"UserId":"{{AdminUser}}","channel":"Web"}""";
    }

    [Test]
    public async Task Renaming_the_school_is_fingerprinted_by_the_expected_revision_and_the_trimmed_name()
    {
        var operation = Guid.NewGuid();
        await Schools.RenameSchoolAsync(School, operation, new(1, " New "), Admin, default);
        Assert.That(
            Fingerprint(operation),
            Is.EqualTo(Hash(Command("RenameSchool", $"\"{School}\"", """{"ExpectedRevision":1,"Name":"New"}""")))
        );
    }

    [Test]
    public async Task Saving_a_branch_is_fingerprinted_by_the_normalised_request_and_the_expected_revision()
    {
        var create = Guid.NewGuid();
        var created = await Branches.SaveBranchAsync(
            School,
            null,
            create,
            new(" Main ", CountryCode: "lt"),
            null,
            Admin,
            default
        );
        const string fields = """{"Name":"Main","AddressLine":null,"City":null,"PostalCode":null,"CountryCode":"LT"}""";
        Assert.That(
            Fingerprint(create),
            Is.EqualTo(Hash(Command("CreateBranch", "null", $$"""{"request":{{fields}},"expected":null}""")))
        );
        var update = Guid.NewGuid();
        var branch = created.Resource.BranchId;
        await Branches.SaveBranchAsync(School, branch, update, new("Main", CountryCode: "LT"), 1, Admin, default);
        Assert.That(
            Fingerprint(update),
            Is.EqualTo(Hash(Command("UpdateBranch", $"\"{branch}\"", $$"""{"request":{{fields}},"expected":1}""")))
        );
    }

    [Test]
    public async Task Saving_a_group_is_fingerprinted_by_the_normalised_request_and_the_expected_revision()
    {
        var create = Guid.NewGuid();
        var created = await Groups.SaveGroupAsync(School, null, create, new(" Group "), null, Admin, default);
        Assert.That(
            Fingerprint(create),
            Is.EqualTo(
                Hash(
                    Command(
                        "CreateGroup",
                        "null",
                        """{"request":{"Name":"Group","BranchId":null,"CategoryCode":null},"expected":null}"""
                    )
                )
            )
        );
        var rename = Guid.NewGuid();
        var group = created.Resource.GroupId;
        await Groups.SaveGroupAsync(School, group, rename, new("Renamed"), 1, Admin, default);
        Assert.That(
            Fingerprint(rename),
            Is.EqualTo(
                Hash(
                    Command(
                        "RenameGroup",
                        $"\"{group}\"",
                        """{"request":{"Name":"Renamed","BranchId":null,"CategoryCode":null},"expected":1}"""
                    )
                )
            )
        );
    }

    [Test]
    public async Task Issuing_and_revoking_an_invitation_are_fingerprinted_by_their_requests()
    {
        var issue = Guid.NewGuid();
        var invitation = (await Issue(operation: issue)).Resource.InvitationId;
        Assert.That(
            Fingerprint(issue),
            Is.EqualTo(
                Hash(
                    Command(
                        "IssueInvitation",
                        "null",
                        $$"""{"TargetUserId":"{{Target}}","Role":1,"CategoryCode":null}"""
                    )
                )
            )
        );
        var revoke = Guid.NewGuid();
        await Invitations.RevokeAsync(School, invitation, revoke, new(1, " Mistake "), Admin, default);
        Assert.That(
            Fingerprint(revoke),
            Is.EqualTo(
                Hash(Command("RevokeInvitation", $"\"{invitation}\"", """{"ExpectedRevision":1,"Reason":"Mistake"}"""))
            )
        );
    }

    [Test]
    public async Task A_coordinated_change_stores_its_command_its_transition_and_its_events_in_these_shapes()
    {
        Activity.Bindings[Student] = new("Student", Student, Target, true);
        var operation = Guid.NewGuid();
        var enrollment = await Changes.ChangeAsync(
            School,
            operation,
            new("CreateEnrollment", School, StudentId: Student, Category: "B"),
            Admin,
            default
        );
        var saved = Store.Rows.OfType<SchoolCoordination>().Single(x => x.OperationId == operation);
        // The saved command also names the user the student belongs to; the fingerprint is of the command as sent.
        var command =
            $$"""{"kind":"CreateEnrollment","targetId":"{{School}}","expectedRevision":0,"studentId":"{{Student}}","category":"B","groupId":null,"programVersionId":null,"teacherId":null,"status":null,"invitationId":null,"permission":null,"reason":null,"userId":"{{Target}}"}""";
        Assert.That(saved.CommandJson, Is.EqualTo(command));
        var hashed =
            $$"""{"Kind":"CreateEnrollment","TargetId":"{{School}}","ExpectedRevision":0,"StudentId":"{{Student}}","Category":"B","GroupId":null,"ProgramVersionId":null,"TeacherId":null,"Status":null,"InvitationId":null,"Permission":null,"Reason":null,"UserId":null}""";
        Assert.That(
            saved.Fingerprint,
            Is.EqualTo(Hash(Command("Coordinate:CreateEnrollment", $"\"{School}\"", hashed)))
        );
        Assert.That(
            Names(saved.TransitionJson),
            Is.EqualTo(
                new[]
                {
                    "schoolId",
                    "operationId",
                    "actorUserId",
                    "beforeRevision",
                    "afterRevision",
                    "targetKind",
                    "targetId",
                    "effectiveFrom",
                    "reducesEligibility",
                    "resourceKind",
                    "resourceId",
                    "rosters",
                }
            )
        );
        TrainingGroup().CategoryCode = "B";
        await Changes.ChangeAsync(
            School,
            Guid.NewGuid(),
            new("AssignGroup", enrollment.ResultId, 1, GroupId: Group, ProgramVersionId: Guid.NewGuid()),
            Admin,
            default
        );
        var events = Store.Rows.OfType<SchoolLearningOutbox>().ToDictionary(x => x.EventType, x => x.Payload);
        Assert.That(
            Names(events["StudentEnrollmentStarted"]),
            Is.EqualTo(new[] { "schoolId", "enrollmentId", "studentId", "drivingLicenseCategory", "startedAt" })
        );
        Assert.That(
            Names(events["StudentAssignedToGroup"]),
            Is.EqualTo(new[] { "schoolId", "enrollmentId", "groupId", "effectiveAt" })
        );
        Assert.That(
            Names(events["SchoolLearningAuthorityChanged"]),
            Is.EqualTo(new[] { "schoolId", "schoolRevision", "changeKind", "effectiveAt" })
        );
    }

    [Test]
    public async Task Every_learning_event_is_stored_as_this_literal_json()
    {
        var effective = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
        const string at = "2026-12-01T09:00:00+00:00";
        var started = Guid.NewGuid();
        var completed = Guid.NewGuid();
        var withdrawn = Guid.NewGuid();
        var membership = Guid.NewGuid();
        var teacher = Guid.NewGuid();
        Store.Rows.Add(
            new StudentEnrollment
            {
                LastOperationId = Guid.NewGuid(),
                SchoolId = School,
                EnrollmentId = completed,
                StudentId = Student,
                CategoryCode = "B",
                Status = EnrollmentStatus.Completed,
                Revision = 2,
            }
        );
        Store.Rows.Add(
            new StudentEnrollment
            {
                LastOperationId = Guid.NewGuid(),
                SchoolId = School,
                EnrollmentId = withdrawn,
                StudentId = Student,
                CategoryCode = "B",
                Status = EnrollmentStatus.Withdrawn,
                Revision = 2,
            }
        );
        Store.Rows.Add(
            new SchoolMembership
            {
                LastOperationId = Guid.NewGuid(),
                SchoolId = School,
                MembershipId = membership,
                UserId = Other,
                Role = SchoolRole.Teacher,
                Revision = 2,
            }
        );
        var coordination = new SchoolCoordination
        {
            ActorUserId = Guid.NewGuid(),
            OperationId = Guid.NewGuid(),
            SchoolId = School,
            AfterRevision = 7,
            EffectiveFrom = effective,
            ResultId = started,
        };
        var writer = Store.Create<LearningEventWriter>(Clock);

        await using var transaction = await Store.UnitOfWork.BeginTransactionAsync(School, true, default);
        await writer.QueueAsync(
            coordination,
            new("CreateEnrollment", Guid.Empty, StudentId: Student, Category: "B"),
            default
        );
        await writer.QueueAsync(coordination, new("EndEnrollment", completed), default);
        await writer.QueueAsync(coordination, new("EndEnrollment", withdrawn), default);
        await writer.QueueAsync(coordination, new("AssignGroup", started, GroupId: Group), default);
        await writer.QueueAsync(coordination, new("RemoveGroup", started, GroupId: Group), default);
        await writer.QueueAsync(coordination, new("AssignTeacher", Group, TeacherId: teacher), default);
        await writer.QueueAsync(coordination, new("EndMembership", membership), default);
        await transaction.CommitAsync(default);

        var events = Store.Rows.OfType<SchoolLearningOutbox>().ToArray();
        string Payload(string type)
        {
            return events.First(x => x.EventType == type).Payload;
        }

        Assert.Multiple(() =>
        {
            Assert.That(
                Payload("StudentEnrollmentStarted"),
                Is.EqualTo(
                    $$"""{"schoolId":"{{School}}","enrollmentId":"{{started}}","studentId":"{{Student}}","drivingLicenseCategory":"B","startedAt":"{{at}}"}"""
                )
            );
            Assert.That(
                Payload("StudentEnrollmentCompleted"),
                Is.EqualTo($$"""{"schoolId":"{{School}}","enrollmentId":"{{completed}}","completedAt":"{{at}}"}""")
            );
            Assert.That(
                Payload("StudentEnrollmentEnded"),
                Is.EqualTo(
                    $$"""{"schoolId":"{{School}}","enrollmentId":"{{withdrawn}}","endReason":"Withdrawn","endedAt":"{{at}}"}"""
                )
            );
            Assert.That(
                Payload("StudentAssignedToGroup"),
                Is.EqualTo(
                    $$"""{"schoolId":"{{School}}","enrollmentId":"{{started}}","groupId":"{{Group}}","effectiveAt":"{{at}}"}"""
                )
            );
            Assert.That(
                Payload("StudentRemovedFromGroup"),
                Is.EqualTo(
                    $$"""{"schoolId":"{{School}}","enrollmentId":"{{started}}","groupId":"{{Group}}","effectiveAt":"{{at}}"}"""
                )
            );
            Assert.That(
                Payload("TeacherAssignedToGroup"),
                Is.EqualTo(
                    $$"""{"schoolId":"{{School}}","groupId":"{{Group}}","teacherId":"{{teacher}}","assignedAt":"{{at}}"}"""
                )
            );
            Assert.That(
                Payload("SchoolMembershipEnded"),
                Is.EqualTo(
                    $$"""{"schoolId":"{{School}}","membershipId":"{{membership}}","userId":"{{Other}}","role":"Teacher","endedAt":"{{at}}"}"""
                )
            );
            Assert.That(
                Payload("SchoolLearningAuthorityChanged"),
                Is.EqualTo(
                    $$"""{"schoolId":"{{School}}","schoolRevision":7,"changeKind":"AssignGroup","effectiveAt":"{{at}}"}"""
                )
            );
            Assert.That(
                events.Select(x => x.EventType),
                Is.EqualTo(
                    new[]
                    {
                        "StudentEnrollmentStarted",
                        "StudentEnrollmentCompleted",
                        "StudentEnrollmentEnded",
                        "StudentAssignedToGroup",
                        "SchoolLearningAuthorityChanged",
                        "StudentRemovedFromGroup",
                        "SchoolLearningAuthorityChanged",
                        "TeacherAssignedToGroup",
                        "SchoolLearningAuthorityChanged",
                        "SchoolMembershipEnded",
                        "SchoolLearningAuthorityChanged",
                    }
                )
            );
        });
    }

    [Test]
    public async Task The_cursor_of_an_invitation_page_is_the_creation_time_the_school_and_the_invitation()
    {
        await Issue();
        await Invitations.IssueAsync(School, Guid.NewGuid(), new(Other, SchoolRole.Teacher), Admin, default);
        var page = await Invitations.SchoolInvitationsAsync(School, 1, null, Admin, default);
        var first = page.Items.Single();
        Assert.That(
            Encoding.UTF8.GetString(Convert.FromBase64String(page.NextCursor!)),
            Is.EqualTo(
                $$"""{"Created":{{JsonSerializer.Serialize(
                    first.CreatedAt
                )}},"School":"{{School}}","Id":"{{first.InvitationId}}"}"""
            )
        );
    }

    [Test]
    public async Task The_access_stamp_of_the_assistant_is_the_hash_of_the_school_the_actor_and_their_authority()
    {
        var membership = Store.Rows.OfType<SchoolMembership>().Single(x => x.UserId == AdminUser).MembershipId;
        var access = await Store.Create<AssistantAccessService>(Clock).ReadAsync(new(School, AdminUser), default);
        Assert.That(
            access.AccessStamp,
            Is.EqualTo(
                Hash(
                    $$"""{"version":1,"school":"{{School}}","actor":"{{AdminUser}}","Status":0,"memberships":[{"MembershipId":"{{membership}}","Role":2,"Revision":1,"StartedAt":"2026-11-22T12:00:00+00:00"}],"grants":[]}"""
                )
            )
        );
    }
}
