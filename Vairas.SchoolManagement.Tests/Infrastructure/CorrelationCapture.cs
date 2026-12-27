namespace Vairas.SchoolManagement.Tests.Infrastructure;

public sealed class CorrelationCapture : HttpMessageHandler
{
    public ConcurrentQueue<CapturedCorrelation> Requests { get; } = new();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Requests.Enqueue(
            new(
                request.RequestUri!.AbsolutePath,
                request.Headers.TryGetValues("X-Correlation-ID", out var values) ? values.Single() : null
            )
        );
        return Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"access_token\":\"synthetic-only\",\"token_type\":\"Bearer\",\"expires_in\":900}",
                    Encoding.UTF8,
                    "application/json"
                ),
            }
        );
    }
}
