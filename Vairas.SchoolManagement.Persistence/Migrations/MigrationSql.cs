namespace Vairas.SchoolManagement.Persistence.Migrations;

/// <summary>Reads the SQL of a migration from the files embedded from <c>Migrations/Sql</c>.</summary>
public static class MigrationSql
{
    public static string Read(string file)
    {
        var name = $"Vairas.SchoolManagement.Persistence.Migrations.Sql.{file}";
        using var stream =
            typeof(MigrationSql).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The migration SQL {file} is not embedded in the assembly.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
