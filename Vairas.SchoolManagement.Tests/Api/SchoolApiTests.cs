namespace Vairas.SchoolManagement.Tests.Api;

/// <summary>The school, its branches and its people over HTTP.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class SchoolApiTests : IntegrationTestBase
{
    [Test]
    public async Task People_names_come_from_real_UM_for_the_administrator_only()
    {
        var school = await Env.SeedSchool(targetTeacher: true);
        using var allowed = await Env.Request(HttpMethod.Get, $"/api/v1/schools/{school}/people", Env.Administrator);
        var text = await allowed.Content.ReadAsStringAsync();
        Assert.That(allowed.StatusCode, Is.EqualTo(HttpStatusCode.OK), text);
        var people = JsonDocument.Parse(text).RootElement.EnumerateArray().ToArray();
        Assert.That(
            people.Select(x => x.GetProperty("userId").GetGuid()),
            Is.EquivalentTo(new[] { Env.Administrator.UserId, Env.Target.UserId })
        );
        Assert.That(people.All(x => !string.IsNullOrWhiteSpace(x.GetProperty("firstName").GetString())), Is.True);
        Assert.That(text, Does.Not.Contain("email").IgnoreCase.And.Not.Contain("phone").IgnoreCase);
        using var teacher = await Env.Request(HttpMethod.Get, $"/api/v1/schools/{school}/people", Env.Target);
        Assert.That(teacher.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        using var outsider = await Env.Request(HttpMethod.Get, $"/api/v1/schools/{school}/people", Env.Outsider);
        Assert.That(outsider.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Foreign_school_lifecycle_is_not_disclosed(bool inactive)
    {
        var school = await Env.SeedSchool();
        if (inactive)
        {
            await IntegrationEnvironment.Sql(
                Env.SchoolOwner,
                $"UPDATE school SET status='Inactive',revision=revision+1,updated_at=GREATEST(clock_timestamp(),updated_at) WHERE school_id='{school:D}'"
            );
        }

        using var foreign = await Env.Request(HttpMethod.Get, $"/api/v1/schools/{school:D}", Env.Outsider);
        using var absent = await Env.Request(HttpMethod.Get, $"/api/v1/schools/{Guid.NewGuid():D}", Env.Outsider);
        Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(absent.StatusCode, Is.EqualTo(foreign.StatusCode));
        var foreignBody = await foreign.Content.ReadFromJsonAsync<JsonElement>();
        var absentBody = await absent.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(
            foreignBody.GetProperty("code").GetString(),
            Is.EqualTo(absentBody.GetProperty("code").GetString())
        );
    }

    [Test]
    public async Task Concurrent_identical_creates_commit_once_and_changed_intent_conflicts()
    {
        var school = await Env.SeedSchool();
        var operation = Guid.NewGuid();
        var route = $"/api/v1/schools/{school}/branches";
        var tasks = Enumerable
            .Range(0, 6)
            .Select(_ => Env.Request(HttpMethod.Post, route, Env.Administrator, new { name = "Concurrent" }, operation))
            .ToArray();
        var responses = await Task.WhenAll(tasks);
        try
        {
            foreach (var r in responses)
            {
                Assert.That(
                    r.StatusCode,
                    Is.AnyOf(HttpStatusCode.Created, HttpStatusCode.OK),
                    await r.Content.ReadAsStringAsync()
                );
            }

            Assert.That(responses.Count(r => r.StatusCode == HttpStatusCode.Created), Is.EqualTo(1));
        }
        finally
        {
            foreach (var r in responses)
            {
                r.Dispose();
            }
        }
        await using var db = Env.OwnerDb();
        Assert.That(await db.Set<Branch>().CountAsync(x => x.SchoolId == school), Is.EqualTo(1));
        using var changed = await Env.Request(
            HttpMethod.Post,
            route,
            Env.Administrator,
            new { name = "Different" },
            operation
        );
        Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), await changed.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Same_key_between_two_authorized_tenants_is_independent_and_foreign_branch_is_rejected()
    {
        var a = await Env.SeedSchool();
        var b = await Env.SeedSchool();
        var key = Guid.NewGuid();
        Guid branch;
        using (
            var first = await Env.Request(
                HttpMethod.Post,
                $"/api/v1/schools/{a}/branches",
                Env.Administrator,
                new { name = "A" },
                key
            )
        )
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), await first.Content.ReadAsStringAsync());
            branch = (await first.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("resource")
                .GetProperty("branchId")
                .GetGuid();
        }
        using (
            var second = await Env.Request(
                HttpMethod.Post,
                $"/api/v1/schools/{b}/branches",
                Env.Administrator,
                new { name = "B" },
                key
            )
        )
        {
            Assert.That(
                second.StatusCode,
                Is.EqualTo(HttpStatusCode.Created),
                await second.Content.ReadAsStringAsync()
            );
        }

        using var foreign = await Env.Request(
            HttpMethod.Post,
            $"/api/v1/schools/{b}/groups",
            Env.Administrator,
            new { name = "Invalid", branchId = branch },
            Guid.NewGuid()
        );
        Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), await foreign.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Command_time_never_precedes_the_last_recorded_command_when_the_database_clock_steps_back()
    {
        var school = await Env.SeedSchool();
        using var issued = await Env.Request(
            HttpMethod.Post,
            $"/api/v1/schools/{school}/invitations",
            Env.Administrator,
            new { targetUserId = Env.Target.UserId, role = "Teacher" },
            Guid.NewGuid()
        );
        Assert.That(issued.StatusCode, Is.EqualTo(HttpStatusCode.Created), await issued.Content.ReadAsStringAsync());
        // A command recorded 30 seconds "in the future" is what the next command sees after the clock stepped back by 30 seconds.
        DateTimeOffset last;
        await using (var connection = new NpgsqlConnection(Env.SchoolOwner))
        {
            await connection.OpenAsync();
            await using var insert = new NpgsqlCommand(
                """
                INSERT INTO school_operation SELECT (jsonb_populate_record(o, jsonb_build_object('operation_id', gen_random_uuid(),
                    'requested_at', clock_timestamp() + interval '30 seconds', 'resolved_at', clock_timestamp() + interval '30 seconds'))).*
                FROM school_operation o WHERE school_id = @school LIMIT 1 RETURNING resolved_at
                """,
                connection
            );
            insert.Parameters.AddWithValue("school", school);
            last = new DateTimeOffset((DateTime)(await insert.ExecuteScalarAsync())!, TimeSpan.Zero);
        }
        using var scope = Env.Factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await using (await unitOfWork.BeginTransactionAsync(school, true, default))
        {
            Assert.That(await unitOfWork.NowAsync(default), Is.GreaterThan(last));
        }

        await using (await unitOfWork.BeginTransactionAsync(school, false, default))
        {
            Assert.That(await unitOfWork.NowAsync(default), Is.LessThan(last));
        }
    }
}
