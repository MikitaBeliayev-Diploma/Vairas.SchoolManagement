namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class GroupRosterMemberConfiguration : IEntityTypeConfiguration<GroupRosterMember>
{
    public void Configure(EntityTypeBuilder<GroupRosterMember> builder)
    {
        builder
            .ToTable("group_roster_member")
            .HasKey(x => new
            {
                x.GroupId,
                x.SchoolId,
                x.MembershipRevision,
                x.MembershipId,
            });
        builder.Property(x => x.GroupId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.MembershipRevision).HasColumnType("bigint").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.MembershipId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.EnrollmentId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.StudentId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.EnrollmentRevision).HasColumnType("bigint").IsRequired();
        builder.Property(x => x.EnrollmentStatus).HasColumnType("sm_enrollment_status").IsRequired();
        builder.Property(x => x.CategoryCode).HasColumnType("varchar(20)").IsRequired();
        builder.Property(x => x.EnrollmentStartedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.EnrollmentEndedAt).HasColumnType("timestamptz");
        builder.Property(x => x.JoinedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.LeftAt).HasColumnType("timestamptz");
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "roster_enrollment_basis",
                "enrollment_revision > 0 AND length(trim(category_code)) > 0"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint("roster_membership_period", "left_at IS NULL OR left_at > joined_at")
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "roster_enrollment_period",
                "enrollment_ended_at IS NULL OR enrollment_ended_at > enrollment_started_at"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "roster_enrollment_shape",
                "(enrollment_status = 'Active' AND enrollment_ended_at IS NULL) OR (enrollment_status <> 'Active' AND enrollment_ended_at IS NOT NULL)"
            )
        );
        builder
            .HasOne<GroupRosterRevision>()
            .WithMany()
            .HasForeignKey("GroupId", "SchoolId", "MembershipRevision")
            .HasPrincipalKey("GroupId", "SchoolId", "MembershipRevision")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<StudentGroupMembership>()
            .WithMany()
            .HasForeignKey("MembershipId", "SchoolId", "GroupId", "EnrollmentId")
            .HasPrincipalKey("MembershipId", "SchoolId", "GroupId", "EnrollmentId")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
