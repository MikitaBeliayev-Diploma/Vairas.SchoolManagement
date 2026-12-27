namespace Vairas.SchoolManagement.Configuration;

public static class ConfigureDatabase
{
    public static IServiceCollection AddSchoolDatabase(this IServiceCollection services)
    {
        services.AddPersistence(provider =>
            provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.SchoolManagement
        );
        return services;
    }
}
