namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("branch").HasKey(x => new { x.BranchId, x.SchoolId });
        builder.Property(x => x.BranchId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnType("varchar(200)").IsRequired();
        builder.Property(x => x.AddressLine).HasColumnType("varchar(300)");
        builder.Property(x => x.City).HasColumnType("varchar(120)");
        builder.Property(x => x.PostalCode).HasColumnType("varchar(30)");
        builder.Property(x => x.CountryCode).HasColumnType("varchar(2)");
        builder.Property(x => x.Status).HasColumnType("sm_status").IsRequired();
        builder.Property(x => x.Revision).HasColumnType("bigint").IsRequired().IsConcurrencyToken();
        builder.Property(x => x.LastOperationId).HasColumnType("uuid").IsRequired();
        builder.ToTable(t => t.HasCheckConstraint("branch_name_revision", "length(trim(name)) > 0 AND revision > 0"));
        builder
            .HasOne<School>()
            .WithMany()
            .HasForeignKey("SchoolId")
            .HasPrincipalKey("SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("LastOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
