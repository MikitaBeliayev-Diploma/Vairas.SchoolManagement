namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class SchoolOperationConfiguration : IEntityTypeConfiguration<SchoolOperation>
{
    public void Configure(EntityTypeBuilder<SchoolOperation> builder)
    {
        builder.ToTable("school_operation").HasKey(x => new { x.OperationId, x.SchoolId });
        builder.Property(x => x.OperationId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.CommandName).HasColumnType("varchar(80)").IsRequired();
        builder.Property(x => x.TargetKind).HasColumnType("varchar(60)").IsRequired();
        builder.Property(x => x.TargetId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.ExpectedRevision).HasColumnType("bigint");
        builder.Property(x => x.ResultingRevision).HasColumnType("bigint");
        builder.Property(x => x.CoordinationRequired).HasColumnType("boolean").IsRequired();
        builder.Property(x => x.ExpectedSchoolRevision).HasColumnType("bigint");
        builder.Property(x => x.ResultingSchoolRevision).HasColumnType("bigint");
        builder.Property(x => x.ActorUserId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.Channel).HasColumnType("sm_channel").IsRequired();
        builder.Property(x => x.Status).HasColumnType("sm_operation_status").IsRequired();
        builder.Property(x => x.RequestFingerprint).HasColumnType("varchar(64)").IsRequired();
        builder.Property(x => x.RequestedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.ResolvedAt).HasColumnType("timestamptz");
        builder.Property(x => x.Reason).HasColumnType("text");
        builder.Property(x => x.OutcomeCode).HasColumnType("varchar(80)");
        builder.Property(x => x.AuthorityBasis).HasColumnType("varchar(200)").IsRequired();
        builder.Property(x => x.ConfirmationId).HasColumnType("uuid");
        builder.Property(x => x.ConfirmedAt).HasColumnType("timestamptz");
        builder.ToTable(t =>
            t.HasCheckConstraint("operation_expected_revision", "expected_revision IS NULL OR expected_revision > 0")
        );
        builder.ToTable(t =>
            t.HasCheckConstraint("operation_result_revision", "resulting_revision IS NULL OR resulting_revision > 0")
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "operation_coordination_revisions",
                "(coordination_required = false AND expected_school_revision IS NULL AND resulting_school_revision IS NULL) OR (coordination_required = true AND expected_school_revision IS NOT NULL AND expected_school_revision > 0 AND (resulting_school_revision IS NULL OR resulting_school_revision = expected_school_revision + 1))"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "operation_coordinated_commit",
                "status <> 'Committed' OR coordination_required = false OR resulting_school_revision IS NOT NULL"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint("operation_confirmation_pair", "(confirmation_id IS NULL) = (confirmed_at IS NULL)")
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "operation_mcp_confirmation",
                "status <> 'Committed' OR channel <> 'MCP' OR confirmation_id IS NOT NULL"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "operation_resolution_shape",
                "(status IN ('Committed','Rejected') AND resolved_at IS NOT NULL) OR (status IN ('Pending','ReconciliationPending') AND resolved_at IS NULL)"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint("operation_resolution_time", "resolved_at IS NULL OR resolved_at >= requested_at")
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "operation_required_metadata",
                "length(trim(command_name)) > 0 AND length(trim(authority_basis)) > 0 AND length(request_fingerprint) = 64"
            )
        );
        builder
            .HasOne<School>()
            .WithMany()
            .HasForeignKey("SchoolId")
            .HasPrincipalKey("SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex("SchoolId", "TargetKind", "TargetId", "RequestedAt");
        builder
            .HasIndex(x => x.SchoolId)
            .IsUnique()
            .HasDatabaseName("sm_one_unresolved_coordination_per_school")
            .HasFilter("coordination_required AND status IN ('Pending', 'ReconciliationPending')");
    }
}
