namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class GroupRosterRevisionConfiguration : IEntityTypeConfiguration<GroupRosterRevision>
{
    public void Configure(EntityTypeBuilder<GroupRosterRevision> builder)
    {
        builder
            .ToTable("group_roster_revision")
            .HasKey(x => new
            {
                x.GroupId,
                x.SchoolId,
                x.MembershipRevision,
            });
        builder.Property(x => x.GroupId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.MembershipRevision).HasColumnType("bigint").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.RecordedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.OperationId).HasColumnType("uuid").IsRequired();
        builder.ToTable(t => t.HasCheckConstraint("roster_revision_positive", "membership_revision > 0"));
        builder
            .HasOne<TrainingGroup>()
            .WithMany()
            .HasForeignKey("GroupId", "SchoolId")
            .HasPrincipalKey("GroupId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("OperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
