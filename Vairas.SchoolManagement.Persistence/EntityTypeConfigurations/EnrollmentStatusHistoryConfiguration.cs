namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class EnrollmentStatusHistoryConfiguration : IEntityTypeConfiguration<EnrollmentStatusHistory>
{
    public void Configure(EntityTypeBuilder<EnrollmentStatusHistory> builder)
    {
        builder
            .ToTable("enrollment_status_history")
            .HasKey(x => new
            {
                x.EnrollmentId,
                x.SchoolId,
                x.EnrollmentRevision,
            });
        builder.Property(x => x.EnrollmentId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.EnrollmentRevision).HasColumnType("bigint").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.FromStatus).HasColumnType("sm_enrollment_status");
        builder.Property(x => x.ToStatus).HasColumnType("sm_enrollment_status").IsRequired();
        builder.Property(x => x.EffectiveAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.RecordedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.OperationId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.CompletionEvidenceId).HasColumnType("uuid");
        builder.Property(x => x.CompletionDependencyRevision).HasColumnType("bigint");
        builder.Property(x => x.CompletionVerifiedAt).HasColumnType("timestamptz");
        builder.ToTable(t => t.HasCheckConstraint("enrollment_history_revision", "enrollment_revision > 0"));
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "enrollment_history_immediate_terminal",
                "isfinite(effective_at) AND isfinite(recorded_at) AND (to_status = 'Active' OR effective_at = recorded_at)"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "enrollment_history_transition",
                "(from_status IS NULL AND to_status = 'Active') OR (from_status IS NOT NULL AND from_status = 'Active' AND to_status <> 'Active')"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "completion_basis_required",
                "to_status <> 'Completed' OR (completion_evidence_id IS NOT NULL AND completion_dependency_revision IS NOT NULL AND completion_dependency_revision > 0 AND completion_verified_at IS NOT NULL)"
            )
        );
        builder
            .HasOne<StudentEnrollment>()
            .WithMany()
            .HasForeignKey("EnrollmentId", "SchoolId")
            .HasPrincipalKey("EnrollmentId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("OperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
