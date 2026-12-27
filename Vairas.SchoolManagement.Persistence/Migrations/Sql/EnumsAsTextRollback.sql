-- Back to the 7 enum types with their labels in the original order. The checks that list the values go: the types
-- refuse any other value themselves. The 11 checks, the 2 exclusion constraints, the partial index and the 4
-- defaults are created again over the enum types.

CREATE TYPE sm_status AS ENUM ('Active', 'Inactive');
CREATE TYPE sm_role AS ENUM ('Student', 'Teacher', 'Administrator');
CREATE TYPE sm_permission AS ENUM ('Assessor', 'SchoolRuleOwner');
CREATE TYPE sm_enrollment_status AS ENUM ('Active', 'Completed', 'Withdrawn', 'Transferred', 'Cancelled');
CREATE TYPE sm_operation_status AS ENUM ('Pending', 'Committed', 'Rejected', 'ReconciliationPending');
CREATE TYPE sm_channel AS ENUM ('Web', 'MCP', 'Internal');
CREATE TYPE sm_invitation_status AS ENUM ('Pending', 'Accepted', 'Revoked');

ALTER TABLE branch
  DROP CONSTRAINT branch_status_known;
ALTER TABLE enrollment_status_history
  DROP CONSTRAINT enrollment_status_history_from_status_known,
  DROP CONSTRAINT enrollment_status_history_to_status_known;
ALTER TABLE group_roster_member
  DROP CONSTRAINT group_roster_member_enrollment_status_known;
ALTER TABLE membership_permission_grant
  DROP CONSTRAINT membership_permission_grant_permission_known;
ALTER TABLE school
  DROP CONSTRAINT school_status_known;
ALTER TABLE school_invitation
  DROP CONSTRAINT school_invitation_role_known,
  DROP CONSTRAINT school_invitation_status_known;
ALTER TABLE school_membership
  DROP CONSTRAINT school_membership_role_known;
ALTER TABLE school_operation
  DROP CONSTRAINT school_operation_channel_known,
  DROP CONSTRAINT school_operation_status_known;
ALTER TABLE student_enrollment
  DROP CONSTRAINT student_enrollment_status_known;

ALTER TABLE enrollment_status_history
  DROP CONSTRAINT enrollment_history_immediate_terminal,
  DROP CONSTRAINT enrollment_history_transition,
  DROP CONSTRAINT completion_basis_required;
ALTER TABLE group_roster_member
  DROP CONSTRAINT roster_enrollment_shape;
ALTER TABLE school_invitation
  DROP CONSTRAINT invitation_category_shape,
  DROP CONSTRAINT invitation_admin_platform_basis,
  DROP CONSTRAINT invitation_state_shape;
ALTER TABLE school_operation
  DROP CONSTRAINT operation_coordinated_commit,
  DROP CONSTRAINT operation_mcp_confirmation,
  DROP CONSTRAINT operation_resolution_shape;
ALTER TABLE student_enrollment
  DROP CONSTRAINT enrollment_lifecycle_shape;
ALTER TABLE school_membership
  DROP CONSTRAINT sm_membership_no_overlap;
ALTER TABLE membership_permission_grant
  DROP CONSTRAINT sm_grant_no_overlap;
DROP INDEX sm_one_unresolved_coordination_per_school;

ALTER TABLE branch
  ALTER COLUMN status DROP DEFAULT,
  ALTER COLUMN status TYPE sm_status USING status::sm_status,
  ALTER COLUMN status SET DEFAULT 'Active';
ALTER TABLE enrollment_status_history
  ALTER COLUMN from_status TYPE sm_enrollment_status USING from_status::sm_enrollment_status,
  ALTER COLUMN to_status TYPE sm_enrollment_status USING to_status::sm_enrollment_status;
ALTER TABLE group_roster_member
  ALTER COLUMN enrollment_status TYPE sm_enrollment_status USING enrollment_status::sm_enrollment_status;
ALTER TABLE membership_permission_grant
  ALTER COLUMN permission TYPE sm_permission USING permission::sm_permission;
ALTER TABLE school
  ALTER COLUMN status DROP DEFAULT,
  ALTER COLUMN status TYPE sm_status USING status::sm_status,
  ALTER COLUMN status SET DEFAULT 'Active';
ALTER TABLE school_invitation
  ALTER COLUMN role TYPE sm_role USING role::sm_role,
  ALTER COLUMN status DROP DEFAULT,
  ALTER COLUMN status TYPE sm_invitation_status USING status::sm_invitation_status,
  ALTER COLUMN status SET DEFAULT 'Pending';
ALTER TABLE school_membership
  ALTER COLUMN role TYPE sm_role USING role::sm_role;
ALTER TABLE school_operation
  ALTER COLUMN channel TYPE sm_channel USING channel::sm_channel,
  ALTER COLUMN status TYPE sm_operation_status USING status::sm_operation_status;
ALTER TABLE student_enrollment
  ALTER COLUMN status DROP DEFAULT,
  ALTER COLUMN status TYPE sm_enrollment_status USING status::sm_enrollment_status,
  ALTER COLUMN status SET DEFAULT 'Active';

ALTER TABLE enrollment_status_history
  ADD CONSTRAINT enrollment_history_immediate_terminal CHECK (isfinite(effective_at) AND isfinite(recorded_at) AND (to_status = 'Active' OR effective_at = recorded_at)),
  ADD CONSTRAINT enrollment_history_transition CHECK ((from_status IS NULL AND to_status = 'Active') OR (from_status IS NOT NULL AND from_status = 'Active' AND to_status <> 'Active')),
  ADD CONSTRAINT completion_basis_required CHECK (to_status <> 'Completed' OR (completion_evidence_id IS NOT NULL AND completion_dependency_revision IS NOT NULL AND completion_dependency_revision > 0 AND completion_verified_at IS NOT NULL));
ALTER TABLE group_roster_member
  ADD CONSTRAINT roster_enrollment_shape CHECK ((enrollment_status = 'Active' AND enrollment_ended_at IS NULL) OR (enrollment_status <> 'Active' AND enrollment_ended_at IS NOT NULL));
ALTER TABLE school_invitation
  ADD CONSTRAINT invitation_category_shape CHECK ((role = 'Student' AND category_code IS NOT NULL AND length(trim(category_code)) > 0) OR (role <> 'Student' AND category_code IS NULL)),
  ADD CONSTRAINT invitation_admin_platform_basis CHECK (role <> 'Administrator' OR issuer_membership_id IS NULL),
  ADD CONSTRAINT invitation_state_shape CHECK ((status = 'Pending' AND accepted_operation_id IS NULL AND accepted_at IS NULL AND result_membership_id IS NULL AND result_enrollment_id IS NULL AND revoked_operation_id IS NULL AND revoked_at IS NULL) OR (status = 'Accepted' AND accepted_operation_id IS NOT NULL AND accepted_at IS NOT NULL AND result_membership_id IS NOT NULL AND revoked_operation_id IS NULL AND revoked_at IS NULL AND ((role = 'Student' AND result_enrollment_id IS NOT NULL) OR (role <> 'Student' AND result_enrollment_id IS NULL))) OR (status = 'Revoked' AND revoked_operation_id IS NOT NULL AND revoked_at IS NOT NULL AND accepted_operation_id IS NULL AND accepted_at IS NULL AND result_membership_id IS NULL AND result_enrollment_id IS NULL));
ALTER TABLE school_operation
  ADD CONSTRAINT operation_coordinated_commit CHECK (status <> 'Committed' OR coordination_required = false OR resulting_school_revision IS NOT NULL),
  ADD CONSTRAINT operation_mcp_confirmation CHECK (status <> 'Committed' OR channel <> 'MCP' OR confirmation_id IS NOT NULL),
  ADD CONSTRAINT operation_resolution_shape CHECK ((status IN ('Committed','Rejected') AND resolved_at IS NOT NULL) OR (status IN ('Pending','ReconciliationPending') AND resolved_at IS NULL));
ALTER TABLE student_enrollment
  ADD CONSTRAINT enrollment_lifecycle_shape CHECK ((status = 'Active' AND ended_at IS NULL) OR (status <> 'Active' AND ended_at IS NOT NULL AND ended_at = status_changed_at));
ALTER TABLE school_membership
  ADD CONSTRAINT sm_membership_no_overlap EXCLUDE USING gist
    (school_id WITH =, user_id WITH =, role WITH =,
     tstzrange(started_at, ended_at, '[)') WITH &&);
ALTER TABLE membership_permission_grant
  ADD CONSTRAINT sm_grant_no_overlap EXCLUDE USING gist
    (school_id WITH =, membership_id WITH =, permission WITH =,
     tstzrange(started_at, ended_at, '[)') WITH &&);
CREATE UNIQUE INDEX sm_one_unresolved_coordination_per_school
  ON school_operation (school_id)
  WHERE coordination_required
    AND status IN ('Pending', 'ReconciliationPending');
