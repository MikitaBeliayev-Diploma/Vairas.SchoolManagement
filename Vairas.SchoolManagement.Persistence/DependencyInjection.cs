namespace Vairas.SchoolManagement.Persistence;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the database context, the repositories and the unit of work. The connection string is asked for
    /// when it is first needed, so a host built for a test can still replace the configuration.
    /// </summary>
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionString
    )
    {
        services.AddDbContext<SchoolDbContext>(
            (provider, options) => SchoolDatabase.Configure(options, connectionString(provider))
        );
        services.AddScoped<ISchoolRepository, SchoolRepository>();
        services.AddScoped<IMembershipRepository, MembershipRepository>();
        services.AddScoped<IMembershipReviewRepository, MembershipReviewRepository>();
        services.AddScoped<IEnrollmentRepository, EnrollmentRepository>();
        services.AddScoped<ITrainingGroupRepository, TrainingGroupRepository>();
        services.AddScoped<IInvitationRepository, InvitationRepository>();
        services.AddScoped<IOperationRepository, OperationRepository>();
        services.AddScoped<IIntegrationInboxRepository, IntegrationInboxRepository>();
        services.AddScoped<ILearningOutboxRepository, LearningOutboxRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        return services;
    }
}
