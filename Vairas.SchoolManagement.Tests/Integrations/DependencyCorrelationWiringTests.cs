namespace Vairas.SchoolManagement.Tests.Integrations;

[TestFixture, Category("Integration")]
public sealed class DependencyCorrelationWiringTests
{
    [Test]
    public async Task Actual_named_client_propagates_cold_and_refreshed_token_request_ids_without_background_leak()
    {
        var clock = new TestClock();
        var capture = new CorrelationCapture();
        await using var factory = new CorrelationFactory(clock, capture);
        using var client = factory.CreateClient();

        using var cold = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        cold.Headers.Add("X-Correlation-ID", "cold-token-request");
        using var first = await client.SendAsync(cold);
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(
            capture.Requests.Single(),
            Is.EqualTo(new CapturedCorrelation("/connect/token", "cold-token-request"))
        );

        using var cached = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        cached.Headers.Add("X-Correlation-ID", "cached-token-request");
        using var second = await client.SendAsync(cached);
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(capture.Requests.Count, Is.EqualTo(1), "A still-valid cached token needs no new OAuth call.");

        clock.Now = clock.Now.AddMinutes(20);
        using var refresh = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        refresh.Headers.Add("X-Correlation-ID", "unsafe id!");
        using var third = await client.SendAsync(refresh);
        Assert.That(third.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var normalized = third.Headers.GetValues("X-Correlation-ID").Single();
        Assert.That(normalized, Is.Not.EqualTo("unsafe id!"));
        Assert.That(capture.Requests.Last(), Is.EqualTo(new CapturedCorrelation("/connect/token", normalized)));

        clock.Now = clock.Now.AddMinutes(20);
        await factory.Services.GetRequiredService<IWorkloadTokenProvider>().GetAsync(default);
        Assert.That(capture.Requests.Last(), Is.EqualTo(new CapturedCorrelation("/connect/token", null)));
        Assert.That(capture.Requests.Count, Is.EqualTo(3));
    }
}
