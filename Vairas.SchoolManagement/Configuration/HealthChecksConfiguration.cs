namespace Vairas.SchoolManagement.Configuration;

public static class HealthChecksConfiguration
{
    private const string DatabaseCheckName = "database";
    private const string ReadyTag = "ready";

    public static IServiceCollection AddServiceHealthChecks(this IServiceCollection services)
    {
        services
            .AddHealthChecks()
            .AddDbContextCheck<SchoolDbContext>(
                DatabaseCheckName,
                tags: [ReadyTag],
                customTestQuery: IsIsolatedAndMigratedAsync
            );
        return services;
    }

    public static WebApplication MapServiceHealthChecks(this WebApplication app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks(
            "/health/ready",
            new HealthCheckOptions { Predicate = registration => registration.Tags.Contains(ReadyTag) }
        );
        return app;
    }

    /// <summary>
    /// Ready means more than an open connection: the service runs under a role that cannot go round row-level
    /// security or change the schema, every table of a school is protected by it, and the last migration is applied.
    /// The catalog of PostgreSQL has no model in EF Core, so the question is asked in SQL.
    /// </summary>
    private static Task<bool> IsIsolatedAndMigratedAsync(SchoolDbContext db, CancellationToken ct)
    {
        return db
            .Database.SqlQueryRaw<bool>(
                """
                SELECT (NOT r.rolsuper AND NOT r.rolbypassrls AND NOT r.rolcreatedb AND NOT r.rolcreaterole
                  AND NOT has_schema_privilege('public','CREATE')
                  AND NOT has_database_privilege(current_database(),'TEMP')
                  AND (SELECT count(*) FROM pg_tables WHERE schemaname='public' AND rowsecurity AND tablename IN
                  ('school','school_operation','branch','school_membership','membership_permission_grant','student_enrollment','enrollment_status_history',
                   'training_group','student_group_membership','teacher_group_assignment','group_roster_revision','group_roster_member','school_invitation'))=13
                  AND NOT EXISTS (SELECT 1 FROM pg_tables WHERE schemaname='public' AND tableowner=current_user)
                  AND to_regprocedure('public.school_self_discovery(uuid,uuid)') IS NOT NULL AND to_regclass('public.membership_review') IS NOT NULL) AS "Value"
                FROM pg_roles r WHERE r.rolname=current_user
                """
            )
            .SingleAsync(ct);
    }
}
