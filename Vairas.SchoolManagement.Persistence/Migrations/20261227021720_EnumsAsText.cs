using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vairas.SchoolManagement.Persistence.Migrations;

/// <summary>
/// Stores the 12 enum columns as text holding the C# name of the value and drops the 7 enum types. No value
/// changes: the labels of the types already were those names. Each column gets a check that lists its values,
/// because a text column does not refuse an unknown one by itself.
/// </summary>
public partial class EnumsAsText : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(MigrationSql.Read("EnumsAsText.sql"));
    }

    /// <summary>Unlike the earlier migrations this one removes nothing, so it can be rolled back.</summary>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(MigrationSql.Read("EnumsAsTextRollback.sql"));
    }
}
