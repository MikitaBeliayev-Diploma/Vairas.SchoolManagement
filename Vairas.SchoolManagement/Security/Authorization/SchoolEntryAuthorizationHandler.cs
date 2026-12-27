namespace Vairas.SchoolManagement.Security.Authorization;

public sealed class SchoolEntryAuthorizationHandler(IOptions<JwtOptions> settings)
    : AuthorizationHandler<SchoolEntryRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        SchoolEntryRequirement requirement
    )
    {
        if (context.Resource is not HttpContext http)
        {
            return;
        }

        if (!http.Request.Path.StartsWithSegments(ApiConstants.InternalPathPrefix))
        {
            if ((await http.AuthenticateAsync(SecurityConstants.UserScheme)).Succeeded)
            {
                context.Succeed(requirement);
            }

            return;
        }
        var result = await http.AuthenticateAsync(SecurityConstants.WorkloadScheme);
        if (!result.Succeeded || result.Principal is null)
        {
            return;
        }

        var client = result.Principal.FindFirstValue(SecurityConstants.SubjectClaim);
        var required = requirement.Scope ?? AuthorizationPolicies.EligibilityRead;
        var scopes = result
            .Principal.FindAll(SecurityConstants.ScopeClaim)
            .SelectMany(x => x.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (
            client is not null
            && settings.Value.WorkloadClients.TryGetValue(client, out var allowed)
            && allowed.Contains(required, StringComparer.Ordinal)
            && scopes.Contains(required, StringComparer.Ordinal)
        )
        {
            context.Succeed(requirement);
        }
    }
}
