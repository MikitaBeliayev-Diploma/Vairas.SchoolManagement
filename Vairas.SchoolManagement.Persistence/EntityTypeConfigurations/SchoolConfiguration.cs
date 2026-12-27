namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class SchoolConfiguration : IEntityTypeConfiguration<School>
{
    public void Configure(EntityTypeBuilder<School> builder)
    {
        builder.ToTable("school").HasKey(x => x.SchoolId);
        builder.Property(x => x.SchoolId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnType("varchar(200)").IsRequired();
        builder.Property(x => x.Status).HasColumnType("sm_status").IsRequired();
        builder.Property(x => x.Revision).HasColumnType("bigint").IsRequired().IsConcurrencyToken();
        builder.Property(x => x.CreatedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.UpdatedAt).HasColumnType("timestamptz").IsRequired();
        builder.ToTable(t => t.HasCheckConstraint("school_name_nonempty", "length(trim(name)) > 0"));
        builder.ToTable(t => t.HasCheckConstraint("school_revision_time", "revision > 0 AND updated_at >= created_at"));
    }
}
