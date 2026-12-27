using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Vairas.SchoolManagement.Business;
using Vairas.SchoolManagement.Configuration.Options;
using Vairas.SchoolManagement.Middleware;

namespace Vairas.SchoolManagement.Integrations;

public sealed class WorkloadTokens(
    IHttpClientFactory factory,
    IOptions<DependencyOptions> optionsSettings,
    TimeProvider clock
) : IWorkloadTokens, IDisposable
{
    private readonly DependencyOptions options = optionsSettings.Value;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Dictionary<string, (string Token, DateTimeOffset Expires)> cache = new(StringComparer.Ordinal);

    public Task<string> GetAsync(CancellationToken ct) => GetAsync(options.Scope, ct);

    public async Task<string> GetAsync(string scope, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (cache.TryGetValue(scope, out var cached) && cached.Expires > clock.GetUtcNow().AddSeconds(30))
            {
                return cached.Token;
            }

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                new Uri(new Uri(options.AuthBaseUrl), "connect/token")
            )
            {
                Content = new FormUrlEncodedContent(
                    new Dictionary<string, string>
                    {
                        ["grant_type"] = "client_credentials",
                        ["client_id"] = options.ClientId,
                        ["client_secret"] = options.ClientSecret,
                        ["scope"] = scope,
                    }
                ),
            };
            using var response = await factory.CreateClient("dependencies").SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }

            var value = await response.Content.ReadFromJsonAsync<Token>(ct);
            if (
                value is null
                || string.IsNullOrWhiteSpace(value.AccessToken)
                || value.TokenType != "Bearer"
                || value.ExpiresIn <= 30
            )
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }

            cache[scope] = (value.AccessToken, clock.GetUtcNow().AddSeconds(Math.Min(value.ExpiresIn, 3600)));
            return value.AccessToken;
        }
        catch (Exception e)
            when (e is HttpRequestException or JsonException
                || e is OperationCanceledException && !ct.IsCancellationRequested
            )
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }
        finally
        {
            gate.Release();
        }
    }

    public void Dispose() => gate.Dispose();

    private sealed record Token(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("token_type")] string TokenType,
        [property: JsonPropertyName("expires_in")] int ExpiresIn
    );
}
