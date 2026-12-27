namespace Vairas.SchoolManagement.Tests.Infrastructure;

/// <summary>Carries a request of one running service to the test host of the service it is addressed to, by the port.</summary>
public sealed class IntegrationBridge(IntegrationEnvironment env) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.RequestUri!.Host != "localhost")
        {
            throw new HttpRequestException("Unexpected integration host.");
        }

        var port = request.RequestUri.Port;
        if (port == 7100 && env.FailAuth || port == 7001 && env.FailUsers)
        {
            return new(HttpStatusCode.ServiceUnavailable);
        }

        var client = port switch
        {
            7100 => env.Auth,
            7001 => env.Users,
            7200 => env.Client,
            7300 => env.Scheduling ?? throw new HttpRequestException("Scheduling test pipeline is not attached."),
            7500 => env.Learning ?? throw new HttpRequestException("Learning test pipeline is not attached."),
            _ => throw new HttpRequestException("Unexpected integration port."),
        };
        using var forward = new HttpRequestMessage(request.Method, request.RequestUri);
        foreach (var h in request.Headers)
        {
            forward.Headers.TryAddWithoutValidation(h.Key, h.Value);
        }

        if (request.Content is not null)
        {
            forward.Content = new ByteArrayContent(await request.Content.ReadAsByteArrayAsync(ct));
            foreach (var h in request.Content.Headers)
            {
                forward.Content.Headers.TryAddWithoutValidation(h.Key, h.Value);
            }
        }
        return await client.SendAsync(forward, ct);
    }
}
