-- The 12 enum columns become text holding the same label, and the 7 enum types are dropped. The labels already
-- are the C# names of the values, so every column converts by a plain cast and no row is rewritten by hand.
--
-- PostgreSQL stores a check, an exclusion constraint and the predicate of a partial index with the type of the
-- column they compare, so the 11 checks, the 2 exclusion constraints and the index that read such a column are
-- dropped first and created again afterwards with the same text. A default is stored with a cast to the enum type
-- as well, so the 4 defaults are dropped and set again. An enum type refused any other value by itself; a text
-- column does not, so each of the 12 columns gets a check that lists its values. The trigger functions compare the
-- columns with plain literals and work with either type; privileges and row-level security policies stay.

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
  ALTER COLUMN status TYPE text USING status::text,
  ALTER COLUMN status SET DEFAULT 'Active';
ALTER TABLE enrollment_status_history
  ALTER COLUMN from_status TYPE text USING from_status::text,
  ALTER COLUMN to_status TYPE text USING to_status::text;
ALTER TABLE group_roster_member
  ALTER COLUMN enrollment_status TYPE text USING enrollment_status::text;
ALTER TABLE membership_permission_grant
  ALTER COLUMN permission TYPE text USING permission::text;
ALTER TABLE school
  ALTER COLUMN status DROP DEFAULT,
  ALTER COLUMN status TYPE text USING status::text,
  ALTER COLUMN status SET DEFAULT 'Active';
ALTER TABLE school_invitation
  ALTER COLUMN role TYPE text USING role::text,
  ALTER COLUMN status DROP DEFAULT,
  ALTER COLUMN status TYPE text USING status::text,
  ALTER COLUMN status SET DEFAULT 'Pending';
ALTER TABLE school_membership
  ALTER COLUMN role TYPE text USING role::text;
ALTER TABLE school_operation
  ALTER COLUMN channel TYPE text USING channel::text,
  ALTER COLUMN status TYPE text USING status::text;
ALTER TABLE student_enrollment
  ALTER COLUMN status DROP DEFAULT,
  ALTER COLUMN status TYPE text USING status::text,
  ALTER COLUMN status SET DEFAULT 'Active';

ALTER TABLE branch
  ADD CONSTRAINT branch_status_known CHECK (status IN ('Active', 'Inactive'));
ALTER TABLE enrollment_status_history
  ADD CONSTRAINT enrollment_status_history_from_status_known CHECK (from_status IN ('Active', 'Completed', 'Withdrawn', 'Transferred', 'Cancelled')),
  ADD CONSTRAINT enrollment_status_history_to_status_known CHECK (to_status IN ('Active', 'Completed', 'Withdrawn', 'Transferred', 'Cancelled'));
ALTER TABLE group_roster_member
  ADD CONSTRAINT group_roster_member_enrollment_status_known CHECK (enrollment_status IN ('Active', 'Completed', 'Withdrawn', 'Transferred', 'Cancelled'));
ALTER TABLE membership_permission_grant
  ADD CONSTRAINT membership_permission_grant_permission_known CHECK (permission IN ('Assessor', 'SchoolRuleOwner'));
ALTER TABLE school
  ADD CONSTRAINT school_status_known CHECK (status IN ('Active', 'Inactive'));
ALTER TABLE school_invitation
  ADD CONSTRAINT school_invitation_role_known CHECK (role IN ('Student', 'Teacher', 'Administrator')),
  ADD CONSTRAINT school_invitation_status_known CHECK (status IN ('Pending', 'Accepted', 'Revoked'));
ALTER TABLE school_membership
  ADD CONSTRAINT school_membership_role_known CHECK (role IN ('Student', 'Teacher', 'Administrator'));
ALTER TABLE school_operation
  ADD CONSTRAINT school_operation_channel_known CHECK (channel IN ('Web', 'MCP', 'Internal')),
  ADD CONSTRAINT school_operation_status_known CHECK (status IN ('Pending', 'Committed', 'Rejected', 'ReconciliationPending'));
ALTER TABLE student_enrollment
  ADD CONSTRAINT student_enrollment_status_known CHECK (status IN ('Active', 'Completed', 'Withdrawn', 'Transferred', 'Cancelled'));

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

DROP TYPE sm_status;
DROP TYPE sm_role;
DROP TYPE sm_permission;
DROP TYPE sm_enrollment_status;
DROP TYPE sm_operation_status;
DROP TYPE sm_channel;
DROP TYPE sm_invitation_status;
