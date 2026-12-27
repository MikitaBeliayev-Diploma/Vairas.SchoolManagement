namespace Vairas.SchoolManagement.Tests.Api;

/// <summary>Invitations over HTTP, with the real Authentication and User Management services behind them.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class InvitationApiTests : IntegrationTestBase
{
    [Test]
    public async Task Administrator_can_discover_school_invitations_with_keyset_pagination()
    {
        var school = await Env.SeedSchool();
        var route = $"/api/v1/schools/{school}/invitations";
        using var issued = await Env.Request(
            HttpMethod.Post,
            route,
            Env.Administrator,
            new { targetUserId = Env.Target.UserId, role = "Teacher" },
            Guid.NewGuid()
        );
        Assert.That(issued.IsSuccessStatusCode, Is.True, await issued.Content.ReadAsStringAsync());
        using var page = await Env.Request(HttpMethod.Get, route + "?limit=1", Env.Administrator);
        Assert.That(page.StatusCode, Is.EqualTo(HttpStatusCode.OK), await page.Content.ReadAsStringAsync());
        var json = await page.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(json.GetProperty("items").GetArrayLength(), Is.EqualTo(1));
        Assert.That(json.GetProperty("items")[0].TryGetProperty("token", out _), Is.False);
        using var denied = await Env.Request(HttpMethod.Get, route, Env.Target);
        Assert.That(denied.StatusCode, Is.AnyOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound));
        using var invalid = await Env.Request(HttpMethod.Get, route + "?cursor=invalid", Env.Administrator);
        Assert.That(invalid.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Inactive_invitation_issuer_cannot_authorize_first_staff_profile()
    {
        var issuer = await Env.NewUser();
        var target = await Env.NewUser();
        var school = await Env.SeedSchool();
        var access = Env.Factory.Services.GetRequiredService<SchoolAccessOptions>();
        var original = access.PlatformOperatorUserIds;
        try
        {
            access.PlatformOperatorUserIds = [.. original, issuer.UserId];
            using var issued = await Env.Request(
                HttpMethod.Post,
                $"/api/v1/schools/{school:D}/invitations",
                issuer,
                new { targetUserId = target.UserId, role = "Teacher" },
                Guid.NewGuid()
            );
            Assert.That(
                issued.StatusCode,
                Is.EqualTo(HttpStatusCode.Created),
                await issued.Content.ReadAsStringAsync()
            );
            var invitation = (await issued.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("resource")
                .GetProperty("invitationId")
                .GetGuid();
            await IntegrationEnvironment.Sql(
                Env.UserOwner,
                $"UPDATE user_profile SET status='Inactive',revision=revision+1,updated_at=GREATEST(clock_timestamp(),created_at) WHERE user_id='{issuer.UserId:D}'"
            );
            using var result = await IntegrationEnvironment.Send(
                Env.Users,
                HttpMethod.Post,
                "/api/v1/users/me/teacher-profile",
                target.Tokens.AccessToken,
                new { schoolId = school, invitationId = invitation },
                Guid.NewGuid()
            );
            Assert.That(
                result.StatusCode,
                Is.EqualTo(HttpStatusCode.Forbidden),
                await result.Content.ReadAsStringAsync()
            );
            await using var connection = new NpgsqlConnection(Env.UserOwner);
            await connection.OpenAsync();
            await using var query = new NpgsqlCommand(
                "SELECT count(*) FROM teacher_profile WHERE user_id = @user",
                connection
            );
            query.Parameters.AddWithValue("user", target.UserId);
            Assert.That(await query.ExecuteScalarAsync(), Is.EqualTo(0L));
            await using var db = Env.OwnerDb();
            Assert.That(
                await db.Set<SchoolMembership>().AnyAsync(x => x.SchoolId == school && x.UserId == target.UserId),
                Is.False
            );
        }
        finally
        {
            access.PlatformOperatorUserIds = original;
        }
    }

    [Test]
    public async Task Invitations_use_real_UM_School_provider_and_gate_denies_new_membership()
    {
        var school = await Env.SeedSchool();
        var collection = $"/api/v1/schools/{school}/invitations";
        using var issued = await Env.Request(
            HttpMethod.Post,
            collection,
            Env.Administrator,
            new { targetUserId = Env.Target.UserId, role = "Teacher" },
            Guid.NewGuid()
        );
        Assert.That(issued.StatusCode, Is.EqualTo(HttpStatusCode.Created), await issued.Content.ReadAsStringAsync());
        var invitation = (await issued.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("resource")
            .GetProperty("invitationId")
            .GetGuid();
        using var profile = await IntegrationEnvironment.Send(
            Env.Users,
            HttpMethod.Post,
            "/api/v1/users/me/teacher-profile",
            Env.Target.Tokens.AccessToken,
            new { schoolId = school, invitationId = invitation },
            Guid.NewGuid()
        );
        Assert.That(profile.StatusCode, Is.EqualTo(HttpStatusCode.Created), await profile.Content.ReadAsStringAsync());
        using var accept = await Env.Request(
            HttpMethod.Post,
            $"{collection}/{invitation}/accept",
            Env.Target,
            new { expectedRevision = 1 },
            Guid.NewGuid()
        );
        Assert.That(
            accept.StatusCode,
            Is.EqualTo(HttpStatusCode.ServiceUnavailable),
            await accept.Content.ReadAsStringAsync()
        );
        Assert.That(
            (await accept.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reason").GetString(),
            Is.EqualTo("ACTIVATION_INTEGRATION_NOT_READY")
        );
        await using var db = Env.OwnerDb();
        Assert.That(
            (await db.Set<SchoolInvitation>().SingleAsync(x => x.InvitationId == invitation)).Status,
            Is.EqualTo(InvitationStatus.Pending)
        );
        Assert.That(
            await db.Set<SchoolMembership>().AnyAsync(x => x.SchoolId == school && x.UserId == Env.Target.UserId),
            Is.False
        );
    }

    [Test]
    public async Task Staff_reuse_accept_revoke_race_has_one_terminal_result()
    {
        var school = await Env.SeedSchool(true);
        using var issue = await Env.Request(
            HttpMethod.Post,
            $"/api/v1/schools/{school}/invitations",
            Env.Administrator,
            new { targetUserId = Env.Target.UserId, role = "Teacher" },
            Guid.NewGuid()
        );
        Assert.That(issue.StatusCode, Is.EqualTo(HttpStatusCode.Created), await issue.Content.ReadAsStringAsync());
        var id = (await issue.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("resource")
            .GetProperty("invitationId")
            .GetGuid();
        using var profile = await IntegrationEnvironment.Send(
            Env.Users,
            HttpMethod.Post,
            "/api/v1/users/me/teacher-profile",
            Env.Target.Tokens.AccessToken,
            new { schoolId = school, invitationId = id },
            Guid.NewGuid()
        );
        Assert.That(profile.IsSuccessStatusCode, Is.True, await profile.Content.ReadAsStringAsync());
        var accept = Env.Request(
            HttpMethod.Post,
            $"/api/v1/schools/{school}/invitations/{id}/accept",
            Env.Target,
            new { expectedRevision = 1 },
            Guid.NewGuid()
        );
        var revoke = Env.Request(
            HttpMethod.Post,
            $"/api/v1/schools/{school}/invitations/{id}/revoke",
            Env.Administrator,
            new { expectedRevision = 1, reason = "race" },
            Guid.NewGuid()
        );
        var responses = await Task.WhenAll(accept, revoke);
        try
        {
            Assert.That(
                responses.Count(x => x.IsSuccessStatusCode),
                Is.EqualTo(1),
                string.Join("\n", await Task.WhenAll(responses.Select(x => x.Content.ReadAsStringAsync())))
            );
        }
        finally
        {
            foreach (var r in responses)
            {
                r.Dispose();
            }
        }
        await using var db = Env.OwnerDb();
        var i = await db.Set<SchoolInvitation>().SingleAsync(x => x.InvitationId == id);
        Assert.That(i.Status, Is.AnyOf(InvitationStatus.Accepted, InvitationStatus.Revoked));
        Assert.That(
            await db.Set<SchoolMembership>().CountAsync(x => x.SchoolId == school && x.UserId == Env.Target.UserId),
            Is.EqualTo(1)
        );
    }

    [Test]
    public async Task Self_discovery_returns_only_exact_target_and_cannot_be_influenced_by_query_userId()
    {
        var school = await Env.SeedSchool();
        Guid id;
        using (
            var issued = await Env.Request(
                HttpMethod.Post,
                $"/api/v1/schools/{school}/invitations",
                Env.Administrator,
                new
                {
                    targetUserId = Env.Target.UserId,
                    role = "Student",
                    categoryCode = "B",
                },
                Guid.NewGuid()
            )
        )
        {
            Assert.That(
                issued.StatusCode,
                Is.EqualTo(HttpStatusCode.Created),
                await issued.Content.ReadAsStringAsync()
            );
            id = (await issued.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("resource")
                .GetProperty("invitationId")
                .GetGuid();
        }
        using (
            var own = await Env.Request(HttpMethod.Get, $"/api/v1/users/me/invitations?schoolId={school}", Env.Target)
        )
        {
            Assert.That(own.StatusCode, Is.EqualTo(HttpStatusCode.OK), await own.Content.ReadAsStringAsync());
            Assert.That(
                (await own.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").GetArrayLength(),
                Is.EqualTo(1)
            );
        }
        using var foreign = await Env.Request(
            HttpMethod.Get,
            $"/api/v1/users/me/invitations?schoolId={school}&userId={Env.Target.UserId}",
            Env.Outsider
        );
        Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(
            (await foreign.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").GetArrayLength(),
            Is.Zero
        );
        using var read = await Env.Request(HttpMethod.Get, $"/api/v1/schools/{school}/invitations/{id}", Env.Outsider);
        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Self_invitation_filter_does_not_disclose_foreign_school_existence(bool inactive)
    {
        var school = await Env.SeedSchool();
        if (inactive)
        {
            await IntegrationEnvironment.Sql(
                Env.SchoolOwner,
                $"UPDATE school SET status='Inactive',revision=revision+1,updated_at=GREATEST(clock_timestamp(),updated_at) WHERE school_id='{school:D}'"
            );
        }

        using var foreign = await Env.Request(
            HttpMethod.Get,
            $"/api/v1/users/me/invitations?schoolId={school:D}",
            Env.Outsider
        );
        using var absent = await Env.Request(
            HttpMethod.Get,
            $"/api/v1/users/me/invitations?schoolId={Guid.NewGuid():D}",
            Env.Outsider
        );
        Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(absent.StatusCode, Is.EqualTo(foreign.StatusCode));
        foreach (var response in new[] { foreign, absent })
        {
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(body.GetProperty("items").GetArrayLength(), Is.Zero);
            Assert.That(body.GetProperty("nextCursor").ValueKind, Is.EqualTo(JsonValueKind.Null));
        }
    }

    [Test]
    public async Task Invitation_keyset_limits_each_school_and_matches_Guid_order_on_PostgreSql()
    {
        var schools = new[] { await Env.SeedSchool(), await Env.SeedSchool() };
        var target = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 11, 24, 0, 0, 0, TimeSpan.Zero);
        var ids = new[]
        {
            "ffffffff-ffff-ffff-ffff-ffffffffffff",
            "80000000-8000-8000-8000-800000000000",
            "7fffffff-ffff-ffff-ffff-ffffffffffff",
            "00000001-0000-0000-0000-000000000000",
        }
            .Select(Guid.Parse)
            .ToArray();
        var expected = new List<(Guid School, Guid Id)>();
        await using var db = Env.OwnerDb();
        foreach (var school in schools)
        {
            foreach (var id in ids)
            {
                var op = Guid.NewGuid();
                db.Add(
                    new SchoolOperation
                    {
                        SchoolId = school,
                        OperationId = op,
                        CommandName = "IsolatedPaginationFixture",
                        TargetKind = "SchoolInvitation",
                        TargetId = id,
                        ActorUserId = Env.Administrator.UserId,
                        Channel = OperationChannel.Internal,
                        Status = OperationStatus.Committed,
                        RequestFingerprint = new string('a', 64),
                        RequestedAt = now,
                        ResolvedAt = now,
                        AuthorityBasis = "synthetic test fixture",
                        OutcomeCode = "TEST_ONLY",
                    }
                );
                db.Add(
                    new SchoolInvitation
                    {
                        SchoolId = school,
                        InvitationId = id,
                        TargetUserId = target,
                        Role = SchoolRole.Teacher,
                        Revision = 1,
                        Status = InvitationStatus.Pending,
                        CreatedAt = now,
                        ExpiresAt = now.AddDays(1),
                        IssuedOperationId = op,
                    }
                );
                expected.Add((school, id));
            }
        }

        await db.SaveChangesAsync();
        var seen = new List<(Guid School, Guid Id)>();
        InvitationCursor? cursor = null;
        while (true)
        {
            var candidates = new List<SchoolInvitation>();
            foreach (var school in schools)
            {
                var rows = await InvitationRepository.PageOfTarget(db, school, target, 3, cursor).ToArrayAsync();
                Assert.That(rows.Length, Is.LessThanOrEqualTo(3));
                candidates.AddRange(rows);
            }
            var page = candidates
                .OrderBy(x => x.CreatedAt)
                .ThenBy(x => x.SchoolId)
                .ThenBy(x => x.InvitationId)
                .Take(2)
                .ToArray();
            if (page.Length == 0)
            {
                break;
            }

            seen.AddRange(page.Select(x => (x.SchoolId, x.InvitationId)));
            Assert.That(seen.Count, Is.LessThanOrEqualTo(expected.Count), "Database cursor did not advance.");
            var last = page.Last();
            cursor = new(last.CreatedAt, last.SchoolId, last.InvitationId);
        }
        Assert.That(seen, Is.EqualTo(expected.OrderBy(x => x.School).ThenBy(x => x.Id)));
    }
}
