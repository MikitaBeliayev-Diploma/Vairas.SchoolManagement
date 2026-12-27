namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class StudentGroupMembershipConfiguration : IEntityTypeConfiguration<StudentGroupMembership>
{
    public void Configure(EntityTypeBuilder<StudentGroupMembership> builder)
    {
        builder.ToTable("student_group_membership").HasKey(x => new { x.MembershipId, x.SchoolId });
        builder.Property(x => x.MembershipId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.EnrollmentId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.GroupId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.JoinedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.LeftAt).HasColumnType("timestamptz");
        builder.Property(x => x.AssociationProgramVersionId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.AssociationVerifiedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.Revision).HasColumnType("bigint").IsRequired().IsConcurrencyToken();
        builder.Property(x => x.LastOperationId).HasColumnType("uuid").IsRequired();
        builder.ToTable(t => t.HasCheckConstraint("student_group_period", "left_at IS NULL OR left_at > joined_at"));
        builder.ToTable(t => t.HasCheckConstraint("association_revision", "revision > 0"));
        builder
            .HasOne<StudentEnrollment>()
            .WithMany()
            .HasForeignKey("EnrollmentId", "SchoolId")
            .HasPrincipalKey("EnrollmentId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<TrainingGroup>()
            .WithMany()
            .HasForeignKey("GroupId", "SchoolId")
            .HasPrincipalKey("GroupId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("LastOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex("SchoolId", "GroupId", "JoinedAt");
        builder.HasIndex("SchoolId", "EnrollmentId", "JoinedAt");
        builder.HasIndex("MembershipId", "SchoolId", "GroupId", "EnrollmentId").IsUnique();
    }
}
