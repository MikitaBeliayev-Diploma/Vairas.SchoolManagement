namespace Vairas.SchoolManagement.Configuration;

public static class AuthorizationConfiguration
{
    public static IServiceCollection AddEntryAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            options.AddPolicy(AuthorizationPolicies.SchoolEntry, policy =>
                policy.AddRequirements(new SchoolEntryRequirement())
            );
            foreach (var scope in AuthorizationPolicies.WorkloadScopes)
            {
                options.AddPolicy(scope, policy => policy.AddRequirements(new SchoolEntryRequirement(scope)));
            }
        });
        services.AddScoped<IAuthorizationHandler, SchoolEntryAuthorizationHandler>();
        return services;
    }
}
