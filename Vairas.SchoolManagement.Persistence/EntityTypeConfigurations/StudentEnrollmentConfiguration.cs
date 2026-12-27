namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class StudentEnrollmentConfiguration : IEntityTypeConfiguration<StudentEnrollment>
{
    public void Configure(EntityTypeBuilder<StudentEnrollment> builder)
    {
        builder.ToTable("student_enrollment").HasKey(x => new { x.EnrollmentId, x.SchoolId });
        builder.Property(x => x.EnrollmentId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.StudentId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.CategoryCode).HasColumnType("varchar(20)").IsRequired();
        builder.Property(x => x.StartedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.EndedAt).HasColumnType("timestamptz");
        builder.Property(x => x.Status).HasColumnType("sm_enrollment_status").IsRequired();
        builder.Property(x => x.StatusChangedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.Revision).HasColumnType("bigint").IsRequired().IsConcurrencyToken();
        builder.Property(x => x.LastOperationId).HasColumnType("uuid").IsRequired();
        builder.ToTable(t =>
            t.HasCheckConstraint("enrollment_category_revision", "length(trim(category_code)) > 0 AND revision > 0")
        );
        builder.ToTable(t => t.HasCheckConstraint("enrollment_period", "ended_at IS NULL OR ended_at > started_at"));
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "enrollment_finite_lifecycle",
                "isfinite(started_at) AND isfinite(status_changed_at) AND (ended_at IS NULL OR isfinite(ended_at))"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "enrollment_lifecycle_shape",
                "(status = 'Active' AND ended_at IS NULL) OR (status <> 'Active' AND ended_at IS NOT NULL AND ended_at = status_changed_at)"
            )
        );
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
        builder.HasIndex("EnrollmentId").IsUnique().HasDatabaseName("sm_enrollment_global_identity");
        builder.HasIndex("SchoolId", "StudentId", "Status");
    }
}
