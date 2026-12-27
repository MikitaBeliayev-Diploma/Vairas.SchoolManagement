namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class TeacherGroupAssignmentConfiguration : IEntityTypeConfiguration<TeacherGroupAssignment>
{
    public void Configure(EntityTypeBuilder<TeacherGroupAssignment> builder)
    {
        builder.ToTable("teacher_group_assignment").HasKey(x => new { x.AssignmentId, x.SchoolId });
        builder.Property(x => x.AssignmentId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.TeacherId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.GroupId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.AssignedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.EndedAt).HasColumnType("timestamptz");
        builder.Property(x => x.Revision).HasColumnType("bigint").IsRequired().IsConcurrencyToken();
        builder.Property(x => x.LastOperationId).HasColumnType("uuid").IsRequired();
        builder.ToTable(t =>
            t.HasCheckConstraint("teacher_assignment_period", "ended_at IS NULL OR ended_at > assigned_at")
        );
        builder.ToTable(t => t.HasCheckConstraint("teacher_assignment_revision", "revision > 0"));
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
        builder.HasIndex("SchoolId", "GroupId", "AssignedAt");
        builder.HasIndex("SchoolId", "TeacherId", "AssignedAt");
    }
}
