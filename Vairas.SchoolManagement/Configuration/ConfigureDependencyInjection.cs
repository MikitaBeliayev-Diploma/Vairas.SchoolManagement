namespace Vairas.SchoolManagement.Configuration;

/// <summary>Application services; infrastructure registrations live in the dedicated Configure* classes.</summary>
public static class ConfigureDependencyInjection
{
    public static IServiceCollection AddSchoolServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddBusiness();
        services.AddScoped<ISchoolActorFactory, SchoolActorFactory>();
        return services;
    }
}
