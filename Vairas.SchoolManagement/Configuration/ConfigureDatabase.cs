namespace Vairas.SchoolManagement.Configuration;

public static class ConfigureDatabase
{
    public static IServiceCollection AddSchoolDatabase(this IServiceCollection services)
    {
        services.AddDbContextFactory<SchoolDbContext>(
            (provider, builder) =>
                SchoolDatabase.Configure(
                    builder,
                    provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.SchoolManagement
                )
        );
        services.AddScoped<ISchoolStore, SchoolStore>();
        return services;
    }
}
