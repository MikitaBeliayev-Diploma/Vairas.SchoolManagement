using Microsoft.EntityFrameworkCore;
using Vairas.SchoolManagement.Domain;

namespace Vairas.SchoolManagement.Persistance;

public static class SchoolModel
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<School>().ToTable("school").HasKey(x => x.SchoolId);
        b.Entity<School>()
            .Property(x => x.SchoolId)
            .HasColumnName("school_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<School>().Property(x => x.Name).HasColumnName("name").HasColumnType("varchar(200)").IsRequired();
        b.Entity<School>().Property(x => x.Status).HasColumnName("status").HasColumnType("sm_status").IsRequired();
        b.Entity<School>()
            .Property(x => x.Revision)
            .HasColumnName("revision")
            .HasColumnType("bigint")
            .IsRequired()
            .IsConcurrencyToken();
        b.Entity<School>()
            .Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<School>()
            .Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<School>().ToTable(t => t.HasCheckConstraint("school_name_nonempty", "length(trim(name)) > 0"));
        b.Entity<School>()
            .ToTable(t => t.HasCheckConstraint("school_revision_time", "revision > 0 AND updated_at >= created_at"));
        b.Entity<SchoolOperation>().ToTable("school_operation").HasKey(x => new { x.OperationId, x.SchoolId });
        b.Entity<SchoolOperation>()
            .Property(x => x.OperationId)
            .HasColumnName("operation_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<SchoolOperation>()
            .Property(x => x.SchoolId)
            .HasColumnName("school_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<SchoolOperation>()
            .Property(x => x.CommandName)
            .HasColumnName("command_name")
            .HasColumnType("varchar(80)")
            .IsRequired();
        b.Entity<SchoolOperation>()
            .Property(x => x.TargetKind)
            .HasColumnName("target_kind")
            .HasColumnType("varchar(60)")
            .IsRequired();
        b.Entity<SchoolOperation>()
            .Property(x => x.TargetId)
            .HasColumnName("target_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<SchoolOperation>()
            .Property(x => x.ExpectedRevision)
            .HasColumnName("expected_revision")
            .HasColumnType("bigint");
        b.Entity<SchoolOperation>()
            .Property(x => x.ResultingRevision)
            .HasColumnName("resulting_revision")
            .HasColumnType("bigint");
        b.Entity<SchoolOperation>()
            .Property(x => x.CoordinationRequired)
            .HasColumnName("coordination_required")
            .HasColumnType("boolean")
            .IsRequired();
        b.Entity<SchoolOperation>()
            .Property(x => x.ExpectedSchoolRevision)
            .HasColumnName("expected_school_revision")
            .HasColumnType("bigint");
        b.Entity<SchoolOperation>()
            .Property(x => x.ResultingSchoolRevision)
            .HasColumnName("resulting_school_revision")
            .HasColumnType("bigint");
        b.Entity<SchoolOperation>()
            .Property(x => x.ActorUserId)
            .HasColumnName("actor_user_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<SchoolOperation>()
            .Property(x => x.Channel)
            .HasColumnName("channel")
            .HasColumnType("sm_channel")
            .IsRequired();
        b.Entity<SchoolOperation>()
            .Property(x => x.Status)
            .HasColumnName("status")
            .HasColumnType("sm_operation_status")
            .IsRequired();
        b.Entity<SchoolOperation>()
            .Property(x => x.RequestFingerprint)
            .HasColumnName("request_fingerprint")
            .HasColumnType("varchar(64)")
            .IsRequired();
        b.Entity<SchoolOperation>()
            .Property(x => x.RequestedAt)
            .HasColumnName("requested_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<SchoolOperation>()
            .Property(x => x.ResolvedAt)
            .HasColumnName("resolved_at")
            .HasColumnType("timestamptz");
        b.Entity<SchoolOperation>().Property(x => x.Reason).HasColumnName("reason").HasColumnType("text");
        b.Entity<SchoolOperation>()
            .Property(x => x.OutcomeCode)
            .HasColumnName("outcome_code")
            .HasColumnType("varchar(80)");
        b.Entity<SchoolOperation>()
            .Property(x => x.AuthorityBasis)
            .HasColumnName("authority_basis")
            .HasColumnType("varchar(200)")
            .IsRequired();
        b.Entity<SchoolOperation>()
            .Property(x => x.ConfirmationId)
            .HasColumnName("confirmation_id")
            .HasColumnType("uuid");
        b.Entity<SchoolOperation>()
            .Property(x => x.ConfirmedAt)
            .HasColumnName("confirmed_at")
            .HasColumnType("timestamptz");
        b.Entity<SchoolOperation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "operation_expected_revision",
                    "expected_revision IS NULL OR expected_revision > 0"
                )
            );
        b.Entity<SchoolOperation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "operation_result_revision",
                    "resulting_revision IS NULL OR resulting_revision > 0"
                )
            );
        b.Entity<SchoolOperation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "operation_coordination_revisions",
                    "(coordination_required = false AND expected_school_revision IS NULL AND resulting_school_revision IS NULL) OR (coordination_required = true AND expected_school_revision IS NOT NULL AND expected_school_revision > 0 AND (resulting_school_revision IS NULL OR resulting_school_revision = expected_school_revision + 1))"
                )
            );
        b.Entity<SchoolOperation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "operation_coordinated_commit",
                    "status <> 'Committed' OR coordination_required = false OR resulting_school_revision IS NOT NULL"
                )
            );
        b.Entity<SchoolOperation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "operation_confirmation_pair",
                    "(confirmation_id IS NULL) = (confirmed_at IS NULL)"
                )
            );
        b.Entity<SchoolOperation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "operation_mcp_confirmation",
                    "status <> 'Committed' OR channel <> 'MCP' OR confirmation_id IS NOT NULL"
                )
            );
        b.Entity<SchoolOperation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "operation_resolution_shape",
                    "(status IN ('Committed','Rejected') AND resolved_at IS NOT NULL) OR (status IN ('Pending','ReconciliationPending') AND resolved_at IS NULL)"
                )
            );
        b.Entity<SchoolOperation>()
            .ToTable(t =>
                t.HasCheckConstraint("operation_resolution_time", "resolved_at IS NULL OR resolved_at >= requested_at")
            );
        b.Entity<SchoolOperation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "operation_required_metadata",
                    "length(trim(command_name)) > 0 AND length(trim(authority_basis)) > 0 AND length(request_fingerprint) = 64"
                )
            );
        b.Entity<Branch>().ToTable("branch").HasKey(x => new { x.BranchId, x.SchoolId });
        b.Entity<Branch>()
            .Property(x => x.BranchId)
            .HasColumnName("branch_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<Branch>()
            .Property(x => x.SchoolId)
            .HasColumnName("school_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<Branch>().Property(x => x.Name).HasColumnName("name").HasColumnType("varchar(200)").IsRequired();
        b.Entity<Branch>().Property(x => x.AddressLine).HasColumnName("address_line").HasColumnType("varchar(300)");
        b.Entity<Branch>().Property(x => x.City).HasColumnName("city").HasColumnType("varchar(120)");
        b.Entity<Branch>().Property(x => x.PostalCode).HasColumnName("postal_code").HasColumnType("varchar(30)");
        b.Entity<Branch>().Property(x => x.CountryCode).HasColumnName("country_code").HasColumnType("varchar(2)");
        b.Entity<Branch>().Property(x => x.Status).HasColumnName("status").HasColumnType("sm_status").IsRequired();
        b.Entity<Branch>()
            .Property(x => x.Revision)
            .HasColumnName("revision")
            .HasColumnType("bigint")
            .IsRequired()
            .IsConcurrencyToken();
        b.Entity<Branch>()
            .Property(x => x.LastOperationId)
            .HasColumnName("last_operation_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<Branch>()
            .ToTable(t => t.HasCheckConstraint("branch_name_revision", "length(trim(name)) > 0 AND revision > 0"));
        b.Entity<SchoolMembership>().ToTable("school_membership").HasKey(x => new { x.MembershipId, x.SchoolId });
        b.Entity<SchoolMembership>()
            .Property(x => x.MembershipId)
            .HasColumnName("membership_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<SchoolMembership>()
            .Property(x => x.SchoolId)
            .HasColumnName("school_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<SchoolMembership>()
            .Property(x => x.UserId)
            .HasColumnName("user_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<SchoolMembership>().Property(x => x.Role).HasColumnName("role").HasColumnType("sm_role").IsRequired();
        b.Entity<SchoolMembership>()
            .Property(x => x.StartedAt)
            .HasColumnName("started_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<SchoolMembership>().Property(x => x.EndedAt).HasColumnName("ended_at").HasColumnType("timestamptz");
        b.Entity<SchoolMembership>()
            .Property(x => x.Revision)
            .HasColumnName("revision")
            .HasColumnType("bigint")
            .IsRequired()
            .IsConcurrencyToken();
        b.Entity<SchoolMembership>()
            .Property(x => x.LastOperationId)
            .HasColumnName("last_operation_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<SchoolMembership>()
            .ToTable(t => t.HasCheckConstraint("membership_period", "ended_at IS NULL OR ended_at > started_at"));
        b.Entity<SchoolMembership>().ToTable(t => t.HasCheckConstraint("membership_revision", "revision > 0"));
        b.Entity<MembershipPermissionGrant>()
            .ToTable("membership_permission_grant")
            .HasKey(x => new { x.GrantId, x.SchoolId });
        b.Entity<MembershipPermissionGrant>()
            .Property(x => x.GrantId)
            .HasColumnName("grant_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<MembershipPermissionGrant>()
            .Property(x => x.SchoolId)
            .HasColumnName("school_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<MembershipPermissionGrant>()
            .Property(x => x.MembershipId)
            .HasColumnName("membership_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<MembershipPermissionGrant>()
            .Property(x => x.Permission)
            .HasColumnName("permission")
            .HasColumnType("sm_permission")
            .IsRequired();
        b.Entity<MembershipPermissionGrant>()
            .Property(x => x.StartedAt)
            .HasColumnName("started_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<MembershipPermissionGrant>()
            .Property(x => x.EndedAt)
            .HasColumnName("ended_at")
            .HasColumnType("timestamptz");
        b.Entity<MembershipPermissionGrant>()
            .Property(x => x.GrantedOperationId)
            .HasColumnName("granted_operation_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<MembershipPermissionGrant>()
            .Property(x => x.EndedOperationId)
            .HasColumnName("ended_operation_id")
            .HasColumnType("uuid");
        b.Entity<MembershipPermissionGrant>()
            .ToTable(t => t.HasCheckConstraint("grant_period", "ended_at IS NULL OR ended_at > started_at"));
        b.Entity<MembershipPermissionGrant>()
            .ToTable(t =>
                t.HasCheckConstraint("grant_end_evidence", "(ended_at IS NULL) = (ended_operation_id IS NULL)")
            );
        b.Entity<StudentEnrollment>().ToTable("student_enrollment").HasKey(x => new { x.EnrollmentId, x.SchoolId });
        b.Entity<StudentEnrollment>()
            .Property(x => x.EnrollmentId)
            .HasColumnName("enrollment_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<StudentEnrollment>()
            .Property(x => x.SchoolId)
            .HasColumnName("school_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<StudentEnrollment>()
            .Property(x => x.StudentId)
            .HasColumnName("student_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<StudentEnrollment>()
            .Property(x => x.CategoryCode)
            .HasColumnName("category_code")
            .HasColumnType("varchar(20)")
            .IsRequired();
        b.Entity<StudentEnrollment>()
            .Property(x => x.StartedAt)
            .HasColumnName("started_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<StudentEnrollment>().Property(x => x.EndedAt).HasColumnName("ended_at").HasColumnType("timestamptz");
        b.Entity<StudentEnrollment>()
            .Property(x => x.Status)
            .HasColumnName("status")
            .HasColumnType("sm_enrollment_status")
            .IsRequired();
        b.Entity<StudentEnrollment>()
            .Property(x => x.StatusChangedAt)
            .HasColumnName("status_changed_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<StudentEnrollment>()
            .Property(x => x.Revision)
            .HasColumnName("revision")
            .HasColumnType("bigint")
            .IsRequired()
            .IsConcurrencyToken();
        b.Entity<StudentEnrollment>()
            .Property(x => x.LastOperationId)
            .HasColumnName("last_operation_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<StudentEnrollment>()
            .ToTable(t =>
                t.HasCheckConstraint("enrollment_category_revision", "length(trim(category_code)) > 0 AND revision > 0")
            );
        b.Entity<StudentEnrollment>()
            .ToTable(t => t.HasCheckConstraint("enrollment_period", "ended_at IS NULL OR ended_at > started_at"));
        b.Entity<StudentEnrollment>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "enrollment_finite_lifecycle",
                    "isfinite(started_at) AND isfinite(status_changed_at) AND (ended_at IS NULL OR isfinite(ended_at))"
                )
            );
        b.Entity<StudentEnrollment>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "enrollment_lifecycle_shape",
                    "(status = 'Active' AND ended_at IS NULL) OR (status <> 'Active' AND ended_at IS NOT NULL AND ended_at = status_changed_at)"
                )
            );
        b.Entity<EnrollmentStatusHistory>()
            .ToTable("enrollment_status_history")
            .HasKey(x => new
            {
                x.EnrollmentId,
                x.SchoolId,
                x.EnrollmentRevision,
            });
        b.Entity<EnrollmentStatusHistory>()
            .Property(x => x.EnrollmentId)
            .HasColumnName("enrollment_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<EnrollmentStatusHistory>()
            .Property(x => x.SchoolId)
            .HasColumnName("school_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<EnrollmentStatusHistory>()
            .Property(x => x.EnrollmentRevision)
            .HasColumnName("enrollment_revision")
            .HasColumnType("bigint")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<EnrollmentStatusHistory>()
            .Property(x => x.FromStatus)
            .HasColumnName("from_status")
            .HasColumnType("sm_enrollment_status");
        b.Entity<EnrollmentStatusHistory>()
            .Property(x => x.ToStatus)
            .HasColumnName("to_status")
            .HasColumnType("sm_enrollment_status")
            .IsRequired();
        b.Entity<EnrollmentStatusHistory>()
            .Property(x => x.EffectiveAt)
            .HasColumnName("effective_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<EnrollmentStatusHistory>()
            .Property(x => x.RecordedAt)
            .HasColumnName("recorded_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<EnrollmentStatusHistory>()
            .Property(x => x.OperationId)
            .HasColumnName("operation_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<EnrollmentStatusHistory>()
            .Property(x => x.CompletionEvidenceId)
            .HasColumnName("completion_evidence_id")
            .HasColumnType("uuid");
        b.Entity<EnrollmentStatusHistory>()
            .Property(x => x.CompletionDependencyRevision)
            .HasColumnName("completion_dependency_revision")
            .HasColumnType("bigint");
        b.Entity<EnrollmentStatusHistory>()
            .Property(x => x.CompletionVerifiedAt)
            .HasColumnName("completion_verified_at")
            .HasColumnType("timestamptz");
        b.Entity<EnrollmentStatusHistory>()
            .ToTable(t => t.HasCheckConstraint("enrollment_history_revision", "enrollment_revision > 0"));
        b.Entity<EnrollmentStatusHistory>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "enrollment_history_immediate_terminal",
                    "isfinite(effective_at) AND isfinite(recorded_at) AND (to_status = 'Active' OR effective_at = recorded_at)"
                )
            );
        b.Entity<EnrollmentStatusHistory>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "enrollment_history_transition",
                    "(from_status IS NULL AND to_status = 'Active') OR (from_status IS NOT NULL AND from_status = 'Active' AND to_status <> 'Active')"
                )
            );
        b.Entity<EnrollmentStatusHistory>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "completion_basis_required",
                    "to_status <> 'Completed' OR (completion_evidence_id IS NOT NULL AND completion_dependency_revision IS NOT NULL AND completion_dependency_revision > 0 AND completion_verified_at IS NOT NULL)"
                )
            );
        b.Entity<TrainingGroup>().ToTable("training_group").HasKey(x => new { x.GroupId, x.SchoolId });
        b.Entity<TrainingGroup>()
            .Property(x => x.GroupId)
            .HasColumnName("group_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<TrainingGroup>()
            .Property(x => x.SchoolId)
            .HasColumnName("school_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<TrainingGroup>().Property(x => x.BranchId).HasColumnName("branch_id").HasColumnType("uuid");
        b.Entity<TrainingGroup>()
            .Property(x => x.Name)
            .HasColumnName("name")
            .HasColumnType("varchar(200)")
            .IsRequired();
        b.Entity<TrainingGroup>()
            .Property(x => x.CategoryCode)
            .HasColumnName("category_code")
            .HasColumnType("varchar(20)");
        b.Entity<TrainingGroup>()
            .Property(x => x.StartedAt)
            .HasColumnName("started_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<TrainingGroup>().Property(x => x.EndedAt).HasColumnName("ended_at").HasColumnType("timestamptz");
        b.Entity<TrainingGroup>()
            .Property(x => x.Revision)
            .HasColumnName("revision")
            .HasColumnType("bigint")
            .IsRequired()
            .IsConcurrencyToken();
        b.Entity<TrainingGroup>()
            .Property(x => x.MembershipRevision)
            .HasColumnName("membership_revision")
            .HasColumnType("bigint")
            .IsRequired();
        b.Entity<TrainingGroup>()
            .Property(x => x.LastOperationId)
            .HasColumnName("last_operation_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<TrainingGroup>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "group_name_revisions",
                    "length(trim(name)) > 0 AND revision > 0 AND membership_revision > 0"
                )
            );
        b.Entity<TrainingGroup>()
            .ToTable(t => t.HasCheckConstraint("group_period", "ended_at IS NULL OR ended_at > started_at"));
        b.Entity<TrainingGroup>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "group_optional_category",
                    "category_code IS NULL OR length(trim(category_code)) > 0"
                )
            );
        b.Entity<StudentGroupMembership>()
            .ToTable("student_group_membership")
            .HasKey(x => new { x.MembershipId, x.SchoolId });
        b.Entity<StudentGroupMembership>()
            .Property(x => x.MembershipId)
            .HasColumnName("membership_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<StudentGroupMembership>()
            .Property(x => x.SchoolId)
            .HasColumnName("school_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<StudentGroupMembership>()
            .Property(x => x.EnrollmentId)
            .HasColumnName("enrollment_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<StudentGroupMembership>()
            .Property(x => x.GroupId)
            .HasColumnName("group_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<StudentGroupMembership>()
            .Property(x => x.JoinedAt)
            .HasColumnName("joined_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<StudentGroupMembership>()
            .Property(x => x.LeftAt)
            .HasColumnName("left_at")
            .HasColumnType("timestamptz");
        b.Entity<StudentGroupMembership>()
            .Property(x => x.AssociationProgramVersionId)
            .HasColumnName("association_program_version_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<StudentGroupMembership>()
            .Property(x => x.AssociationVerifiedAt)
            .HasColumnName("association_verified_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<StudentGroupMembership>()
            .Property(x => x.Revision)
            .HasColumnName("revision")
            .HasColumnType("bigint")
            .IsRequired()
            .IsConcurrencyToken();
        b.Entity<StudentGroupMembership>()
            .Property(x => x.LastOperationId)
            .HasColumnName("last_operation_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<StudentGroupMembership>()
            .ToTable(t => t.HasCheckConstraint("student_group_period", "left_at IS NULL OR left_at > joined_at"));
        b.Entity<StudentGroupMembership>().ToTable(t => t.HasCheckConstraint("association_revision", "revision > 0"));
        b.Entity<TeacherGroupAssignment>()
            .ToTable("teacher_group_assignment")
            .HasKey(x => new { x.AssignmentId, x.SchoolId });
        b.Entity<TeacherGroupAssignment>()
            .Property(x => x.AssignmentId)
            .HasColumnName("assignment_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<TeacherGroupAssignment>()
            .Property(x => x.SchoolId)
            .HasColumnName("school_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<TeacherGroupAssignment>()
            .Property(x => x.TeacherId)
            .HasColumnName("teacher_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<TeacherGroupAssignment>()
            .Property(x => x.GroupId)
            .HasColumnName("group_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<TeacherGroupAssignment>()
            .Property(x => x.AssignedAt)
            .HasColumnName("assigned_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<TeacherGroupAssignment>()
            .Property(x => x.EndedAt)
            .HasColumnName("ended_at")
            .HasColumnType("timestamptz");
        b.Entity<TeacherGroupAssignment>()
            .Property(x => x.Revision)
            .HasColumnName("revision")
            .HasColumnType("bigint")
            .IsRequired()
            .IsConcurrencyToken();
        b.Entity<TeacherGroupAssignment>()
            .Property(x => x.LastOperationId)
            .HasColumnName("last_operation_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<TeacherGroupAssignment>()
            .ToTable(t =>
                t.HasCheckConstraint("teacher_assignment_period", "ended_at IS NULL OR ended_at > assigned_at")
            );
        b.Entity<TeacherGroupAssignment>()
            .ToTable(t => t.HasCheckConstraint("teacher_assignment_revision", "revision > 0"));
        b.Entity<GroupRosterRevision>()
            .ToTable("group_roster_revision")
            .HasKey(x => new
            {
                x.GroupId,
                x.SchoolId,
                x.MembershipRevision,
            });
        b.Entity<GroupRosterRevision>()
            .Property(x => x.GroupId)
            .HasColumnName("group_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<GroupRosterRevision>()
            .Property(x => x.SchoolId)
            .HasColumnName("school_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<GroupRosterRevision>()
            .Property(x => x.MembershipRevision)
            .HasColumnName("membership_revision")
            .HasColumnType("bigint")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<GroupRosterRevision>()
            .Property(x => x.RecordedAt)
            .HasColumnName("recorded_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<GroupRosterRevision>()
            .Property(x => x.OperationId)
            .HasColumnName("operation_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<GroupRosterRevision>()
            .ToTable(t => t.HasCheckConstraint("roster_revision_positive", "membership_revision > 0"));
        b.Entity<GroupRosterMember>()
            .ToTable("group_roster_member")
            .HasKey(x => new
            {
                x.GroupId,
                x.SchoolId,
                x.MembershipRevision,
                x.MembershipId,
            });
        b.Entity<GroupRosterMember>()
            .Property(x => x.GroupId)
            .HasColumnName("group_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<GroupRosterMember>()
            .Property(x => x.SchoolId)
            .HasColumnName("school_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<GroupRosterMember>()
            .Property(x => x.MembershipRevision)
            .HasColumnName("membership_revision")
            .HasColumnType("bigint")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<GroupRosterMember>()
            .Property(x => x.MembershipId)
            .HasColumnName("membership_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<GroupRosterMember>()
            .Property(x => x.EnrollmentId)
            .HasColumnName("enrollment_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<GroupRosterMember>()
            .Property(x => x.StudentId)
            .HasColumnName("student_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<GroupRosterMember>()
            .Property(x => x.EnrollmentRevision)
            .HasColumnName("enrollment_revision")
            .HasColumnType("bigint")
            .IsRequired();
        b.Entity<GroupRosterMember>()
            .Property(x => x.EnrollmentStatus)
            .HasColumnName("enrollment_status")
            .HasColumnType("sm_enrollment_status")
            .IsRequired();
        b.Entity<GroupRosterMember>()
            .Property(x => x.CategoryCode)
            .HasColumnName("category_code")
            .HasColumnType("varchar(20)")
            .IsRequired();
        b.Entity<GroupRosterMember>()
            .Property(x => x.EnrollmentStartedAt)
            .HasColumnName("enrollment_started_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<GroupRosterMember>()
            .Property(x => x.EnrollmentEndedAt)
            .HasColumnName("enrollment_ended_at")
            .HasColumnType("timestamptz");
        b.Entity<GroupRosterMember>()
            .Property(x => x.JoinedAt)
            .HasColumnName("joined_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<GroupRosterMember>().Property(x => x.LeftAt).HasColumnName("left_at").HasColumnType("timestamptz");
        b.Entity<GroupRosterMember>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "roster_enrollment_basis",
                    "enrollment_revision > 0 AND length(trim(category_code)) > 0"
                )
            );
        b.Entity<GroupRosterMember>()
            .ToTable(t => t.HasCheckConstraint("roster_membership_period", "left_at IS NULL OR left_at > joined_at"));
        b.Entity<GroupRosterMember>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "roster_enrollment_period",
                    "enrollment_ended_at IS NULL OR enrollment_ended_at > enrollment_started_at"
                )
            );
        b.Entity<GroupRosterMember>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "roster_enrollment_shape",
                    "(enrollment_status = 'Active' AND enrollment_ended_at IS NULL) OR (enrollment_status <> 'Active' AND enrollment_ended_at IS NOT NULL)"
                )
            );
        b.Entity<SchoolInvitation>().ToTable("school_invitation").HasKey(x => new { x.InvitationId, x.SchoolId });
        b.Entity<SchoolInvitation>()
            .Property(x => x.InvitationId)
            .HasColumnName("invitation_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<SchoolInvitation>()
            .Property(x => x.SchoolId)
            .HasColumnName("school_id")
            .HasColumnType("uuid")
            .IsRequired()
            .ValueGeneratedNever();
        b.Entity<SchoolInvitation>()
            .Property(x => x.TargetUserId)
            .HasColumnName("target_user_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<SchoolInvitation>().Property(x => x.Role).HasColumnName("role").HasColumnType("sm_role").IsRequired();
        b.Entity<SchoolInvitation>()
            .Property(x => x.CategoryCode)
            .HasColumnName("category_code")
            .HasColumnType("varchar(20)");
        b.Entity<SchoolInvitation>()
            .Property(x => x.IssuerMembershipId)
            .HasColumnName("issuer_membership_id")
            .HasColumnType("uuid");
        b.Entity<SchoolInvitation>()
            .Property(x => x.Status)
            .HasColumnName("status")
            .HasColumnType("sm_invitation_status")
            .IsRequired();
        b.Entity<SchoolInvitation>()
            .Property(x => x.Revision)
            .HasColumnName("revision")
            .HasColumnType("bigint")
            .IsRequired()
            .IsConcurrencyToken();
        b.Entity<SchoolInvitation>()
            .Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<SchoolInvitation>()
            .Property(x => x.ExpiresAt)
            .HasColumnName("expires_at")
            .HasColumnType("timestamptz")
            .IsRequired();
        b.Entity<SchoolInvitation>()
            .Property(x => x.IssuedOperationId)
            .HasColumnName("issued_operation_id")
            .HasColumnType("uuid")
            .IsRequired();
        b.Entity<SchoolInvitation>()
            .Property(x => x.AcceptedOperationId)
            .HasColumnName("accepted_operation_id")
            .HasColumnType("uuid");
        b.Entity<SchoolInvitation>()
            .Property(x => x.AcceptedAt)
            .HasColumnName("accepted_at")
            .HasColumnType("timestamptz");
        b.Entity<SchoolInvitation>()
            .Property(x => x.ResultMembershipId)
            .HasColumnName("result_membership_id")
            .HasColumnType("uuid");
        b.Entity<SchoolInvitation>()
            .Property(x => x.ResultEnrollmentId)
            .HasColumnName("result_enrollment_id")
            .HasColumnType("uuid");
        b.Entity<SchoolInvitation>()
            .Property(x => x.RevokedOperationId)
            .HasColumnName("revoked_operation_id")
            .HasColumnType("uuid");
        b.Entity<SchoolInvitation>()
            .Property(x => x.RevokedAt)
            .HasColumnName("revoked_at")
            .HasColumnType("timestamptz");
        b.Entity<SchoolInvitation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "invitation_revision_expiry",
                    "revision > 0 AND isfinite(created_at) AND isfinite(expires_at) AND expires_at > created_at"
                )
            );
        b.Entity<SchoolInvitation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "invitation_category_shape",
                    "(role = 'Student' AND category_code IS NOT NULL AND length(trim(category_code)) > 0) OR (role <> 'Student' AND category_code IS NULL)"
                )
            );
        b.Entity<SchoolInvitation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "invitation_admin_platform_basis",
                    "role <> 'Administrator' OR issuer_membership_id IS NULL"
                )
            );
        b.Entity<SchoolInvitation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "invitation_state_shape",
                    "(status = 'Pending' AND accepted_operation_id IS NULL AND accepted_at IS NULL AND result_membership_id IS NULL AND result_enrollment_id IS NULL AND revoked_operation_id IS NULL AND revoked_at IS NULL) OR (status = 'Accepted' AND accepted_operation_id IS NOT NULL AND accepted_at IS NOT NULL AND result_membership_id IS NOT NULL AND revoked_operation_id IS NULL AND revoked_at IS NULL AND ((role = 'Student' AND result_enrollment_id IS NOT NULL) OR (role <> 'Student' AND result_enrollment_id IS NULL))) OR (status = 'Revoked' AND revoked_operation_id IS NOT NULL AND revoked_at IS NOT NULL AND accepted_operation_id IS NULL AND accepted_at IS NULL AND result_membership_id IS NULL AND result_enrollment_id IS NULL)"
                )
            );
        b.Entity<SchoolInvitation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "invitation_accept_time",
                    "accepted_at IS NULL OR (isfinite(accepted_at) AND accepted_at >= created_at AND accepted_at < expires_at)"
                )
            );
        b.Entity<SchoolInvitation>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "invitation_revoke_time",
                    "revoked_at IS NULL OR (isfinite(revoked_at) AND revoked_at >= created_at)"
                )
            );
        b.Entity<SchoolInvitation>()
            .HasOne<School>()
            .WithMany()
            .HasForeignKey("SchoolId")
            .HasPrincipalKey("SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<SchoolInvitation>()
            .HasOne<SchoolMembership>()
            .WithMany()
            .HasForeignKey("IssuerMembershipId", "SchoolId")
            .HasPrincipalKey("MembershipId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<SchoolInvitation>()
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("IssuedOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<SchoolInvitation>()
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("AcceptedOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<SchoolInvitation>()
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("RevokedOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<SchoolInvitation>()
            .HasOne<SchoolMembership>()
            .WithMany()
            .HasForeignKey("ResultMembershipId", "SchoolId")
            .HasPrincipalKey("MembershipId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<SchoolInvitation>()
            .HasOne<StudentEnrollment>()
            .WithMany()
            .HasForeignKey("ResultEnrollmentId", "SchoolId")
            .HasPrincipalKey("EnrollmentId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<SchoolOperation>()
            .HasOne<School>()
            .WithMany()
            .HasForeignKey("SchoolId")
            .HasPrincipalKey("SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Branch>()
            .HasOne<School>()
            .WithMany()
            .HasForeignKey("SchoolId")
            .HasPrincipalKey("SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<SchoolMembership>()
            .HasOne<School>()
            .WithMany()
            .HasForeignKey("SchoolId")
            .HasPrincipalKey("SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<StudentEnrollment>()
            .HasOne<School>()
            .WithMany()
            .HasForeignKey("SchoolId")
            .HasPrincipalKey("SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<TrainingGroup>()
            .HasOne<School>()
            .WithMany()
            .HasForeignKey("SchoolId")
            .HasPrincipalKey("SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<TrainingGroup>()
            .HasOne<Branch>()
            .WithMany()
            .HasForeignKey("BranchId", "SchoolId")
            .HasPrincipalKey("BranchId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Branch>()
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("LastOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<SchoolMembership>()
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("LastOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<StudentEnrollment>()
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("LastOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<TrainingGroup>()
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("LastOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<MembershipPermissionGrant>()
            .HasOne<SchoolMembership>()
            .WithMany()
            .HasForeignKey("MembershipId", "SchoolId")
            .HasPrincipalKey("MembershipId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<MembershipPermissionGrant>()
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("GrantedOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<MembershipPermissionGrant>()
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("EndedOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<EnrollmentStatusHistory>()
            .HasOne<StudentEnrollment>()
            .WithMany()
            .HasForeignKey("EnrollmentId", "SchoolId")
            .HasPrincipalKey("EnrollmentId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<EnrollmentStatusHistory>()
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("OperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<StudentGroupMembership>()
            .HasOne<StudentEnrollment>()
            .WithMany()
            .HasForeignKey("EnrollmentId", "SchoolId")
            .HasPrincipalKey("EnrollmentId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<StudentGroupMembership>()
            .HasOne<TrainingGroup>()
            .WithMany()
            .HasForeignKey("GroupId", "SchoolId")
            .HasPrincipalKey("GroupId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<StudentGroupMembership>()
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("LastOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<TeacherGroupAssignment>()
            .HasOne<TrainingGroup>()
            .WithMany()
            .HasForeignKey("GroupId", "SchoolId")
            .HasPrincipalKey("GroupId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<TeacherGroupAssignment>()
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("LastOperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<GroupRosterRevision>()
            .HasOne<TrainingGroup>()
            .WithMany()
            .HasForeignKey("GroupId", "SchoolId")
            .HasPrincipalKey("GroupId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<GroupRosterRevision>()
            .HasOne<SchoolOperation>()
            .WithMany()
            .HasForeignKey("OperationId", "SchoolId")
            .HasPrincipalKey("OperationId", "SchoolId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<GroupRosterMember>()
            .HasOne<GroupRosterRevision>()
            .WithMany()
            .HasForeignKey("GroupId", "SchoolId", "MembershipRevision")
            .HasPrincipalKey("GroupId", "SchoolId", "MembershipRevision")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<GroupRosterMember>()
            .HasOne<StudentGroupMembership>()
            .WithMany()
            .HasForeignKey("MembershipId", "SchoolId", "GroupId", "EnrollmentId")
            .HasPrincipalKey("MembershipId", "SchoolId", "GroupId", "EnrollmentId")
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<SchoolOperation>().HasIndex("SchoolId", "TargetKind", "TargetId", "RequestedAt");
        b.Entity<SchoolMembership>().HasIndex("SchoolId", "UserId", "Role", "StartedAt");
        b.Entity<MembershipPermissionGrant>().HasIndex("MembershipId", "SchoolId", "Permission", "StartedAt");
        b.Entity<StudentEnrollment>()
            .HasIndex("EnrollmentId")
            .IsUnique()
            .HasDatabaseName("sm_enrollment_global_identity");
        b.Entity<StudentEnrollment>().HasIndex("SchoolId", "StudentId", "Status");
        b.Entity<StudentGroupMembership>().HasIndex("SchoolId", "GroupId", "JoinedAt");
        b.Entity<StudentGroupMembership>().HasIndex("SchoolId", "EnrollmentId", "JoinedAt");
        b.Entity<StudentGroupMembership>().HasIndex("MembershipId", "SchoolId", "GroupId", "EnrollmentId").IsUnique();
        b.Entity<TeacherGroupAssignment>().HasIndex("SchoolId", "GroupId", "AssignedAt");
        b.Entity<TeacherGroupAssignment>().HasIndex("SchoolId", "TeacherId", "AssignedAt");
        b.Entity<SchoolInvitation>().HasIndex("IssuedOperationId", "SchoolId").IsUnique();
        b.Entity<SchoolInvitation>().HasIndex("AcceptedOperationId", "SchoolId").IsUnique();
        b.Entity<SchoolInvitation>().HasIndex("RevokedOperationId", "SchoolId").IsUnique();
        b.Entity<SchoolInvitation>().HasIndex("SchoolId", "TargetUserId", "Status", "ExpiresAt");
        b.Entity<SchoolOperation>()
            .HasIndex(x => x.SchoolId)
            .IsUnique()
            .HasDatabaseName("sm_one_unresolved_coordination_per_school")
            .HasFilter("coordination_required AND status IN ('Pending', 'ReconciliationPending')");
    }
}
