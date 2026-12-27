namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class SchoolMembershipConfiguration : IEntityTypeConfiguration<SchoolMembership>
{
    public void Configure(EntityTypeBuilder<SchoolMembership> builder)
    {
        builder.ToTable("school_membership").HasKey(x => new { x.MembershipId, x.SchoolId });
        builder.Property(x => x.MembershipId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.Role).HasColumnType("sm_role").IsRequired();
        builder.Property(x => x.StartedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.EndedAt).HasColumnType("timestamptz");
        builder.Property(x => x.Revision).HasColumnType("bigint").IsRequired().IsConcurrencyToken();
        builder.Property(x => x.LastOperationId).HasColumnType("uuid").IsRequired();
        builder.ToTable(t => t.HasCheckConstraint("membership_period", "ended_at IS NULL OR ended_at > started_at"));
        builder.ToTable(t => t.HasCheckConstraint("membership_revision", "revision > 0"));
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
        builder.HasIndex("SchoolId", "UserId", "Role", "StartedAt");
    }
}
