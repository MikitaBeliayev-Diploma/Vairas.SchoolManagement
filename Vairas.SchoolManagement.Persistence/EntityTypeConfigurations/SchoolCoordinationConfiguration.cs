namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class SchoolCoordinationConfiguration : IEntityTypeConfiguration<SchoolCoordination>
{
    public void Configure(EntityTypeBuilder<SchoolCoordination> builder)
    {
        builder.ToTable("school_coordination").HasKey(x => new { x.OperationId, x.SchoolId });
    }
}
