namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class MembershipPermissionGrantConfiguration : IEntityTypeConfiguration<MembershipPermissionGrant>
{
    public void Configure(EntityTypeBuilder<MembershipPermissionGrant> builder)
    {
        builder.ToTable("membership_permission_grant").HasKey(x => new { x.GrantId, x.SchoolId });
        builder.Property(x => x.GrantId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.MembershipId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.Permission).HasColumnType("sm_permission").IsRequired();
        builder.Property(x => x.StartedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.EndedAt).HasColumnType("timestamptz");
        builder.Property(x => x.GrantedOperationId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.EndedOperationId).HasColumnType("uuid");
        builder.ToTable(t => t.HasCheckConstraint("grant_period", "ended_at IS NULL OR ended_at > started_at"));
        builder.ToTable(t =>
            t.HasCheckConstraint("grant_end_evidence", "(ended_at IS NULL) = (ended_operation_id IS NULL)")
        );
        builder
            .HasOne<SchoolMembership>()
            .WithMany()
            .HasForeignKey("MembershipId", "SchoolId")
            .HasPrincipalKey("MembershipId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("GrantedOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("EndedOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex("MembershipId", "SchoolId", "Permission", "StartedAt");
    }
}
