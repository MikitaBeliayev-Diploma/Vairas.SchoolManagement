namespace Vairas.SchoolManagement.Configuration;

public static class HttpClientsConfiguration
{
    public static IServiceCollection AddDependencyHttpClients(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddTransient<DependencyCorrelationHandler>();
        services
            .AddHttpClient(ApiConstants.DependencyHttpClient, client => client.Timeout = TimeSpan.FromSeconds(5))
            .AddHttpMessageHandler<DependencyCorrelationHandler>();
        services.AddSingleton<IWorkloadTokenProvider, WorkloadTokenProvider>();
        services.AddScoped<IDependencyClient, DependencyClient>();
        services.AddScoped<IUserActivity, UserActivityClient>();
        services.AddScoped<ILearningCompletionClient, LearningCompletionClient>();
        services.AddScoped<ISchoolSchedulingClient, SchoolSchedulingClient>();
        return services;
    }
}
