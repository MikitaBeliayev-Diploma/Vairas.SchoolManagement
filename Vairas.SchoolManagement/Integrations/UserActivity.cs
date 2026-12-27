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

public sealed class UserActivity(IDependencyTransport transport, IOptions<DependencyOptions> optionsSettings)
    : IUserActivity
{
    private readonly DependencyOptions options = optionsSettings.Value;

    public async Task RequireActiveAsync(Guid id, CancellationToken ct)
    {
        SchoolRules.Id(id);
        var status = await transport.SendAsync<Status>(
            options.UserManagementBaseUrl,
            $"internal/v1/users/{id:D}/status",
            null,
            null,
            ct
        );
        if (status.UserId != id)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        if (!status.Active)
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }
    }

    public async Task<ProfileBinding> BindingAsync(string kind, Guid profileId, CancellationToken ct)
    {
        var binding = await transport.SendAsync<ProfileBinding>(
            options.UserManagementBaseUrl,
            $"internal/v1/profiles/{kind.ToLowerInvariant()}/{profileId:D}",
            null,
            null,
            ct
        );
        if (binding.ProfileId != profileId || binding.Kind != kind || binding.UserId == Guid.Empty)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        return binding;
    }

    public Task<UserRoleProfiles> RoleProfilesAsync(Guid userId, CancellationToken ct) =>
        transport.SendAsync<UserRoleProfiles>(
            options.UserManagementBaseUrl,
            $"internal/v1/users/{userId:D}/role-profiles",
            null,
            null,
            ct
        );

    public async Task<IReadOnlyList<PersonName>> NamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct)
    {
        var result = new List<PersonName>();
        foreach (var chunk in userIds.Distinct().Chunk(500))
        {
            var page = await transport.SendAsync<PersonName[]>(
                options.UserManagementBaseUrl,
                "internal/v1/users/names",
                new { userIds = chunk },
                null,
                ct,
                options.NamesScope
            );
            if (page.Any(x => !chunk.Contains(x.UserId)))
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }

            result.AddRange(page);
        }
        return result;
    }

    private sealed record Status(Guid UserId, bool Active);
}
