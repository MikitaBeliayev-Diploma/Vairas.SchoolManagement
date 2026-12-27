namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class TrainingGroupConfiguration : IEntityTypeConfiguration<TrainingGroup>
{
    public void Configure(EntityTypeBuilder<TrainingGroup> builder)
    {
        builder.ToTable("training_group").HasKey(x => new { x.GroupId, x.SchoolId });
        builder.Property(x => x.GroupId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.BranchId).HasColumnType("uuid");
        builder.Property(x => x.Name).HasColumnType("varchar(200)").IsRequired();
        builder.Property(x => x.CategoryCode).HasColumnType("varchar(20)");
        builder.Property(x => x.StartedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.EndedAt).HasColumnType("timestamptz");
        builder.Property(x => x.Revision).HasColumnType("bigint").IsRequired().IsConcurrencyToken();
        builder.Property(x => x.MembershipRevision).HasColumnType("bigint").IsRequired();
        builder.Property(x => x.LastOperationId).HasColumnType("uuid").IsRequired();
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "group_name_revisions",
                "length(trim(name)) > 0 AND revision > 0 AND membership_revision > 0"
            )
        );
        builder.ToTable(t => t.HasCheckConstraint("group_period", "ended_at IS NULL OR ended_at > started_at"));
        builder.ToTable(t =>
            t.HasCheckConstraint("group_optional_category", "category_code IS NULL OR length(trim(category_code)) > 0")
        );
        builder
            .HasOne<School>()
            .WithMany()
            .HasForeignKey("SchoolId")
            .HasPrincipalKey("SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<Branch>()
            .WithMany()
            .HasForeignKey("BranchId", "SchoolId")
            .HasPrincipalKey("BranchId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("LastOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
