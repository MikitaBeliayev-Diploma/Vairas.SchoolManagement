namespace Vairas.SchoolManagement.Tests.Api;

/// <summary>Health checks and the OpenAPI document of the running service.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class ServiceApiTests : IntegrationTestBase
{
    [Test]
    public async Task Readiness_and_actual_openapi_are_available()
    {
        using var authHealth = await Env.Auth.GetAsync("/health/ready");
        Assert.That(authHealth.StatusCode, Is.EqualTo(HttpStatusCode.OK), await authHealth.Content.ReadAsStringAsync());
        using var userHealth = await Env.Users.GetAsync("/health/ready");
        Assert.That(userHealth.StatusCode, Is.EqualTo(HttpStatusCode.OK), await userHealth.Content.ReadAsStringAsync());
        using var health = await Env.Client.GetAsync("/health/ready");
        Assert.That(health.StatusCode, Is.EqualTo(HttpStatusCode.OK), await health.Content.ReadAsStringAsync());
        using var live = await Env.Client.GetAsync("/health/live");
        Assert.That(live.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var response = await Env.Client.GetAsync("/openapi/v1.json");
        var json = await response.Content.ReadAsStringAsync();
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), json);
        using var document = JsonDocument.Parse(json);
        Assert.That(document.RootElement.GetProperty("paths").EnumerateObject().Count(), Is.GreaterThan(15));
        var parsed = OpenApiDocument.Parse(json, "json");
        Assert.That(parsed.Diagnostic!.Errors, Is.Empty);
        Assert.That(parsed.Document!.Validate(ValidationRuleSet.GetDefaultRuleSet()).ToArray(), Is.Empty);
        Directory.CreateDirectory(Path.Combine(IntegrationEnvironment.Root, ".cache"));
        await File.WriteAllTextAsync(
            Path.Combine(IntegrationEnvironment.Root, ".cache/school-management.openapi.json"),
            json
        );
    }
}
