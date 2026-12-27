namespace Vairas.SchoolManagement.Persistence;

public static class SchoolDatabase
{
    public static DbContextOptionsBuilder<SchoolDbContext> UseSchool(
        this DbContextOptionsBuilder<SchoolDbContext> builder,
        string connection
    )
    {
        Configure(builder, connection);
        return builder;
    }

    public static void Configure(DbContextOptionsBuilder builder, string connection)
    {
        builder.UseNpgsql(connection);
    }
}
