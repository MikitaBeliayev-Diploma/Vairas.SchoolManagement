namespace Vairas.SchoolManagement.Configuration;

public static class WorkersConfiguration
{
    /// <summary>
    /// The worker that carries unfinished school changes through, the one that publishes events for
    /// LearningTracking and the one that consumes the events of the owner of users.
    /// </summary>
    public static IServiceCollection AddBackgroundWorkers(this IServiceCollection services)
    {
        services.AddSingleton<ServiceBusClients>();
        services.AddHostedService<SchoolCoordinationWorker>();
        services.AddHostedService<LearningOutboxWorker>();
        services.AddHostedService<SchoolInboxWorker>();
        return services;
    }
}
