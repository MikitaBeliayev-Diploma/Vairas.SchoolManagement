namespace Vairas.SchoolManagement.Integrations;

public sealed class DependencyClient(
    IHttpClientFactory factory,
    IWorkloadTokenProvider tokens,
    IHttpContextAccessor accessor
) : IDependencyClient
{
    public async Task<T> SendAsync<T>(
        string origin,
        string route,
        object? body,
        string? userToken,
        CancellationToken ct,
        string? workloadScope = null
    )
    {
        try
        {
            using var request = new HttpRequestMessage(
                body is null ? HttpMethod.Get : HttpMethod.Post,
                new Uri(new Uri(origin), route)
            );
            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }

            request.Headers.Authorization = new AuthenticationHeaderValue(
                SecurityConstants.BearerScheme,
                userToken
                    ?? (workloadScope is null ? await tokens.GetAsync(ct) : await tokens.GetAsync(workloadScope, ct))
            );
            if (accessor.HttpContext is HttpContext http)
            {
                request.Headers.Add(ApiConstants.CorrelationIdHeader, CorrelationMiddleware.GetId(http));
            }

            using var response = await factory.CreateClient(ApiConstants.DependencyHttpClient).SendAsync(request, ct);
            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
            {
                throw new ForbiddenException(FailureReasons.AccessDenied);
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                if (userToken is not null)
                {
                    throw new UnauthorizedException(FailureReasons.SessionInvalid);
                }

                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }
            if (!response.IsSuccessStatusCode)
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }

            return await response.Content.ReadFromJsonAsync<T>(
                new JsonSerializerOptions(JsonSerializerDefaults.Web)
                {
                    Converters = { new JsonStringEnumConverter() },
                },
                ct
            ) ?? throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }
        catch (Exception e)
            when (e is HttpRequestException or JsonException
                || e is OperationCanceledException && !ct.IsCancellationRequested
            )
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }
    }
}
