namespace Vairas.SchoolManagement.Tests.Api;

/// <summary>The routes other services call with a workload token.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class InternalApiTests : IntegrationTestBase
{
    [Test]
    public async Task Vehicle_authority_is_workload_scoped_and_uses_real_Auth_UM_and_School_state()
    {
        var school = await Env.SeedSchool();
        var token = await Env.Workload("vehicle-management", "school.vehicle-authority.read");
        using var allowed = await IntegrationEnvironment.Send(
            Env.Client,
            HttpMethod.Post,
            "/internal/v1/vehicle-authority/validate",
            token,
            new { schoolId = school, actorUserId = Env.Administrator.UserId }
        );
        Assert.That(allowed.StatusCode, Is.EqualTo(HttpStatusCode.OK), await allowed.Content.ReadAsStringAsync());
        var basis = await allowed.Content.ReadFromJsonAsync<VehicleAuthorityResponse>();
        Assert.That(basis!.Allowed, Is.True);
        Assert.That(basis.ActorUserId, Is.EqualTo(Env.Administrator.UserId));
        using var denied = await IntegrationEnvironment.Send(
            Env.Client,
            HttpMethod.Post,
            "/internal/v1/vehicle-authority/validate",
            token,
            new { schoolId = school, actorUserId = Env.Outsider.UserId }
        );
        Assert.That(denied.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await denied.Content.ReadFromJsonAsync<VehicleAuthorityResponse>())!.Allowed, Is.False);
        using var user = await IntegrationEnvironment.Send(
            Env.Client,
            HttpMethod.Post,
            "/internal/v1/vehicle-authority/validate",
            Env.Administrator.Tokens.AccessToken,
            new { schoolId = school, actorUserId = Env.Administrator.UserId }
        );
        Assert.That(user.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Planning_references_are_confirmed_only_for_the_school_administrator_and_own_resources()
    {
        var school = await Env.SeedSchool(targetTeacher: true);
        var other = await Env.SeedSchool();
        using var scope = Env.Factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ISchedulingReferenceService>();
        var allowed = await service.PlanningReferencesAsync(new(school, Env.Administrator.UserId, [], [], []), default);
        Assert.That(allowed.Allowed, Is.True);
        // An identifier that is not this school's enrollment or group is denied without saying whether it exists elsewhere.
        Assert.That(
            Assert
                .CatchAsync<VairasBaseException>(async () =>
                    await service.PlanningReferencesAsync(
                        new(school, Env.Administrator.UserId, [Guid.NewGuid()], [], []),
                        default
                    )
                )!
                .Reason.Code,
            Is.EqualTo("ACCESS_DENIED")
        );
        Assert.That(
            Assert
                .CatchAsync<VairasBaseException>(async () =>
                    await service.PlanningReferencesAsync(
                        new(school, Env.Administrator.UserId, [], [Guid.NewGuid()], []),
                        default
                    )
                )!
                .Reason.Code,
            Is.EqualTo("ACCESS_DENIED")
        );
        Assert.That(
            Assert.CatchAsync<VairasBaseException>(async () =>
                await service.PlanningReferencesAsync(
                    new(school, Env.Administrator.UserId, [], [], [Guid.NewGuid()]),
                    default
                )
            ),
            Is.Not.Null
        );
        // Only an administrator of that school may ask.
        Assert.That(
            Assert.CatchAsync<VairasBaseException>(async () =>
                await service.PlanningReferencesAsync(new(school, Env.Target.UserId, [], [], []), default)
            ),
            Is.Not.Null
        );
        Assert.That(
            Assert.CatchAsync<VairasBaseException>(async () =>
                await service.PlanningReferencesAsync(new(other, Env.Outsider.UserId, [], [], []), default)
            ),
            Is.Not.Null
        );
    }
}
