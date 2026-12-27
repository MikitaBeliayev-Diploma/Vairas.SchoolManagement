namespace Vairas.SchoolManagement.Persistence.EntityTypeConfigurations;

public sealed class SchoolInvitationConfiguration : IEntityTypeConfiguration<SchoolInvitation>
{
    public void Configure(EntityTypeBuilder<SchoolInvitation> builder)
    {
        builder.ToTable("school_invitation").HasKey(x => new { x.InvitationId, x.SchoolId });
        builder.Property(x => x.InvitationId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.TargetUserId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.Role).HasColumnType("sm_role").IsRequired();
        builder.Property(x => x.CategoryCode).HasColumnType("varchar(20)");
        builder.Property(x => x.IssuerMembershipId).HasColumnType("uuid");
        builder.Property(x => x.Status).HasColumnType("sm_invitation_status").IsRequired();
        builder.Property(x => x.Revision).HasColumnType("bigint").IsRequired().IsConcurrencyToken();
        builder.Property(x => x.CreatedAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.ExpiresAt).HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.IssuedOperationId).HasColumnType("uuid").IsRequired();
        builder.Property(x => x.AcceptedOperationId).HasColumnType("uuid");
        builder.Property(x => x.AcceptedAt).HasColumnType("timestamptz");
        builder.Property(x => x.ResultMembershipId).HasColumnType("uuid");
        builder.Property(x => x.ResultEnrollmentId).HasColumnType("uuid");
        builder.Property(x => x.RevokedOperationId).HasColumnType("uuid");
        builder.Property(x => x.RevokedAt).HasColumnType("timestamptz");
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "invitation_revision_expiry",
                "revision > 0 AND isfinite(created_at) AND isfinite(expires_at) AND expires_at > created_at"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "invitation_category_shape",
                "(role = 'Student' AND category_code IS NOT NULL AND length(trim(category_code)) > 0) OR (role <> 'Student' AND category_code IS NULL)"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "invitation_admin_platform_basis",
                "role <> 'Administrator' OR issuer_membership_id IS NULL"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "invitation_state_shape",
                "(status = 'Pending' AND accepted_operation_id IS NULL AND accepted_at IS NULL AND result_membership_id IS NULL AND result_enrollment_id IS NULL AND revoked_operation_id IS NULL AND revoked_at IS NULL) OR (status = 'Accepted' AND accepted_operation_id IS NOT NULL AND accepted_at IS NOT NULL AND result_membership_id IS NOT NULL AND revoked_operation_id IS NULL AND revoked_at IS NULL AND ((role = 'Student' AND result_enrollment_id IS NOT NULL) OR (role <> 'Student' AND result_enrollment_id IS NULL))) OR (status = 'Revoked' AND revoked_operation_id IS NOT NULL AND revoked_at IS NOT NULL AND accepted_operation_id IS NULL AND accepted_at IS NULL AND result_membership_id IS NULL AND result_enrollment_id IS NULL)"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "invitation_accept_time",
                "accepted_at IS NULL OR (isfinite(accepted_at) AND accepted_at >= created_at AND accepted_at < expires_at)"
            )
        );
        builder.ToTable(t =>
            t.HasCheckConstraint(
                "invitation_revoke_time",
                "revoked_at IS NULL OR (isfinite(revoked_at) AND revoked_at >= created_at)"
            )
        );
        builder
            .HasOne<School>()
            .WithMany()
            .HasForeignKey("SchoolId")
            .HasPrincipalKey("SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<SchoolMembership>()
            .WithMany()
            .HasForeignKey("IssuerMembershipId", "SchoolId")
            .HasPrincipalKey("MembershipId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("IssuedOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("AcceptedOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("RevokedOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<SchoolMembership>()
            .WithMany()
            .HasForeignKey("ResultMembershipId", "SchoolId")
            .HasPrincipalKey("MembershipId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<StudentEnrollment>()
            .WithMany()
            .HasForeignKey("ResultEnrollmentId", "SchoolId")
            .HasPrincipalKey("EnrollmentId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex("IssuedOperationId", "SchoolId").IsUnique();
        builder.HasIndex("AcceptedOperationId", "SchoolId").IsUnique();
        builder.HasIndex("RevokedOperationId", "SchoolId").IsUnique();
        builder.HasIndex("SchoolId", "TargetUserId", "Status", "ExpiresAt");
    }
}
