namespace Vairas.SchoolManagement.Tests.Api;

/// <summary>Who is let in: tokens, sessions, workload scopes and what happens when a neighbour does not answer.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class AdmissionApiTests : IntegrationTestBase
{
    [Test]
    public async Task Real_Auth_and_UM_admit_actor_but_profile_without_membership_does_not()
    {
        var school = await Env.SeedSchool();
        using var allowed = await Env.Request(HttpMethod.Get, $"/api/v1/schools/{school}", Env.Administrator);
        Assert.That(allowed.StatusCode, Is.EqualTo(HttpStatusCode.OK), await allowed.Content.ReadAsStringAsync());
        using var denied = await Env.Request(HttpMethod.Get, $"/api/v1/schools/{school}", Env.Outsider);
        Assert.That(denied.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), await denied.Content.ReadAsStringAsync());
        using var anonymous = await Env.Request(HttpMethod.Get, $"/api/v1/schools/{school}", null);
        Assert.That(anonymous.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Missing_dependency_denies_new_admission()
    {
        var school = await Env.SeedSchool();
        try
        {
            Env.FailUsers = true;
            using var r = await Env.Request(
                HttpMethod.Post,
                $"/api/v1/schools/{school}/branches",
                Env.Administrator,
                new { name = "Must not exist" },
                Guid.NewGuid()
            );
            Assert.That(
                r.StatusCode,
                Is.EqualTo(HttpStatusCode.ServiceUnavailable),
                await r.Content.ReadAsStringAsync()
            );
        }
        finally
        {
            Env.FailUsers = false;
        }
        await using var db = Env.OwnerDb();
        Assert.That(await db.Set<Branch>().AnyAsync(x => x.SchoolId == school), Is.False);
    }

    [Test]
    public async Task Workload_scope_and_client_allowlist_are_independent_of_user_token()
    {
        var school = await Env.SeedSchool();
        var token = await Env.Workload("user-management", "identity.validate");
        using var denied = await IntegrationEnvironment.Send(
            Env.Client,
            HttpMethod.Post,
            "/internal/v1/profile-provisioning/validate",
            token,
            new
            {
                actorUserId = Env.Target.UserId,
                targetUserId = Env.Target.UserId,
                schoolId = school,
                invitationId = (Guid?)null,
                role = "Teacher",
                bootstrap = false,
            }
        );
        Assert.That(denied.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized).Or.EqualTo(HttpStatusCode.Forbidden));
        token = await Env.Workload("user-management", "school.profile-provisioning");
        using var allowed = await IntegrationEnvironment.Send(
            Env.Client,
            HttpMethod.Post,
            "/internal/v1/profile-provisioning/validate",
            token,
            new
            {
                actorUserId = Env.Target.UserId,
                targetUserId = Env.Target.UserId,
                schoolId = school,
                invitationId = (Guid?)null,
                role = "Teacher",
                bootstrap = false,
            }
        );
        Assert.That(allowed.StatusCode, Is.EqualTo(HttpStatusCode.OK), await allowed.Content.ReadAsStringAsync());
        Assert.That(
            (await allowed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("allowed").GetBoolean(),
            Is.False
        );
    }

    [Test]
    public async Task Global_deactivation_denies_next_admission_without_withdrawing_school_membership()
    {
        var user = await Env.NewUser();
        var school = await Env.SeedSchool();
        using var scope = Env.Factory.Services.CreateScope();
        Env.Factory.Services.GetRequiredService<SchoolAccessOptions>().PlatformOperatorUserIds =
        [
            Env.Administrator.UserId,
            user.UserId,
        ];
        using (var allowed = await Env.Request(HttpMethod.Get, $"/api/v1/schools/{school}", user))
        {
            Assert.That(allowed.StatusCode, Is.EqualTo(HttpStatusCode.OK), await allowed.Content.ReadAsStringAsync());
        }
        // Fixture controls UM primary state; the School admission path remains real HTTP.
        await IntegrationEnvironment.Sql(
            Env.UserOwner,
            $"UPDATE user_profile SET status='Inactive',revision=revision+1,updated_at=GREATEST(created_at,clock_timestamp()) WHERE user_id='{user.UserId:D}'"
        );
        using var denied = await Env.Request(HttpMethod.Get, $"/api/v1/schools/{school}", user);
        Assert.That(denied.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), await denied.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Revoked_session_cannot_use_still_unexpired_signed_user_JWT()
    {
        var user = await Env.NewUser();
        var school = await Env.SeedSchool();
        using (var scope = Env.AuthFactory.Services.CreateScope())
        {
            await scope
                .ServiceProvider.GetRequiredService<IAuthenticationService>()
                .RevokeSessionAsync(
                    new(user.Tokens.SessionId, Guid.NewGuid()),
                    new(user.Tokens.IdentityId, user.Tokens.SessionId),
                    new(Guid.NewGuid()),
                    default
                );
        }

        using var result = await Env.Request(HttpMethod.Get, $"/api/v1/schools/{school}", user);
        Assert.That(
            result.StatusCode,
            Is.EqualTo(HttpStatusCode.Unauthorized),
            await result.Content.ReadAsStringAsync()
        );
    }

    [Test]
    public async Task Workload_JWT_cannot_impersonate_interactive_user()
    {
        var school = await Env.SeedSchool();
        var token = await Env.Workload("user-management", "school.profile-provisioning");
        using var r = await IntegrationEnvironment.Send(Env.Client, HttpMethod.Get, $"/api/v1/schools/{school}", token);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Malformed_missing_and_untrusted_input_returns_problem_details()
    {
        var school = await Env.SeedSchool();
        var route = $"/api/v1/schools/{school}/invitations";
        foreach (
            var body in new object[]
            {
                new { targetUserId = Env.Target.UserId },
                new
                {
                    targetUserId = Env.Target.UserId,
                    role = "Teacher",
                    status = "Accepted",
                },
                new { targetUserId = Guid.Empty, role = "Teacher" },
            }
        )
        {
            using var r = await Env.Request(HttpMethod.Post, route, Env.Administrator, body, Guid.NewGuid());
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), await r.Content.ReadAsStringAsync());
            Assert.That(r.Content.Headers.ContentType!.MediaType, Is.EqualTo("application/problem+json"));
            var p = await r.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(p.TryGetProperty("correlationId", out _), Is.True);
        }
        using var noKey = await Env.Request(
            HttpMethod.Post,
            route,
            Env.Administrator,
            new { targetUserId = Env.Target.UserId, role = "Teacher" }
        );
        Assert.That(noKey.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }
}
