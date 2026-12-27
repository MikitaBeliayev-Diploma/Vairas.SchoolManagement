namespace Vairas.SchoolManagement.Domain.Constants;

/// <summary>
/// Every reason this service refuses or fails for. The code is what the services on the internal routes receive, what
/// the web client finds its text by and what a rejected operation keeps, so it never changes; the sentence is what a
/// person reads.
/// </summary>
public static class FailureReasons
{
    // The request itself is wrong.
    public static readonly FailureReason ValidationFailed = new("VALIDATION_FAILED", "The request is invalid.");

    // The caller is not identified.
    public static readonly FailureReason UserSessionTokenRequired = new(
        "INVALID_IDENTITY",
        "A valid user token with a session is required."
    );
    public static readonly FailureReason BearerTokenRequired = new("INVALID_IDENTITY", "A bearer token is required.");
    public static readonly FailureReason SessionInvalid = new("SESSION_INVALID", "The user session is invalid.");
    public static readonly FailureReason SessionNotActive = new("SESSION_INVALID", "The session is not active.");

    // The caller may not do this, or may not learn that the resource exists.
    public static readonly FailureReason AccessDenied = new("ACCESS_DENIED", "Access denied.");
    public static readonly FailureReason NotFound = new("NOT_FOUND", "Resource not found or not visible.");

    // The command conflicts with what the school holds now.
    public static readonly FailureReason RevisionConflict = new(
        "REVISION_CONFLICT",
        "The command conflicts with current state."
    );

    /// <summary>The change would overlap a relationship that already holds, such as a permission granted twice.</summary>
    public static readonly FailureReason RelationshipConflict = new(
        "RELATIONSHIP_CONFLICT",
        "The command conflicts with existing state."
    );
    public static readonly FailureReason OperationKeyReuse = new(
        "OPERATION_KEY_REUSE",
        "The command conflicts with current state."
    );
    public static readonly FailureReason IdempotencyKeyReused = new(
        "IDEMPOTENCY_KEY_REUSED",
        "The command conflicts with current state."
    );
    public static readonly FailureReason EventIdReused = new(
        "EVENT_ID_REUSED",
        "The command conflicts with current state."
    );
    public static readonly FailureReason InvitationTerminal = new(
        "INVITATION_TERMINAL",
        "The command conflicts with current state."
    );
    public static readonly FailureReason EnrollmentExists = new(
        "ENROLLMENT_EXISTS",
        "The command conflicts with current state."
    );
    public static readonly FailureReason CategoryMismatch = new(
        "CATEGORY_MISMATCH",
        "The command conflicts with current state."
    );
    public static readonly FailureReason GroupCategoryMismatch = new(
        "GROUP_CATEGORY_MISMATCH",
        "The command conflicts with current state."
    );
    public static readonly FailureReason AmbiguousProgrammeAssociation = new(
        "AMBIGUOUS_PROGRAMME_ASSOCIATION",
        "The command conflicts with current state."
    );
    public static readonly FailureReason GroupReassignmentRequiresRemoval = new(
        "GROUP_REASSIGNMENT_REQUIRES_REMOVAL",
        "The command conflicts with current state."
    );
    public static readonly FailureReason RemoveGroupFirst = new(
        "REMOVE_GROUP_FIRST",
        "The command conflicts with current state."
    );
    public static readonly FailureReason GroupIntervalInvalid = new(
        "GROUP_INTERVAL_INVALID",
        "The command conflicts with current state."
    );
    public static readonly FailureReason AmbiguousParticipant = new(
        "AMBIGUOUS_PARTICIPANT",
        "The command conflicts with current state."
    );
    public static readonly FailureReason IdentityUnresolved = new(
        "IDENTITY_UNRESOLVED",
        "The command conflicts with current state."
    );
    public static readonly FailureReason IdentityHoldExists = new(
        "IDENTITY_HOLD_EXISTS",
        "The command conflicts with current state."
    );
    public static readonly FailureReason ReviewAlreadyResolved = new(
        "REVIEW_ALREADY_RESOLVED",
        "The command conflicts with current state."
    );
    public static readonly FailureReason PlanningResourcesIncomplete = new(
        "PLANNING_RESOURCES_INCOMPLETE",
        "The command conflicts with current state."
    );
    public static readonly FailureReason LocalCommitCannotAbort = new(
        "LOCAL_COMMIT_CANNOT_ABORT",
        "The command conflicts with current state."
    );

    // Another service refused its part of the change.
    public static readonly FailureReason SchedulingRejected = new(
        "SCHEDULING_REJECTED",
        "The command conflicts with current state."
    );
    public static readonly FailureReason ProgrammeNotApplicable = new(
        "PROGRAMME_NOT_APPLICABLE",
        "The command conflicts with current state."
    );
    public static readonly FailureReason LearningCompletionNotReady = new(
        "LEARNING_COMPLETION_NOT_READY",
        "The command conflicts with current state."
    );

    // The invitation can no longer be used.
    public static readonly FailureReason InvitationExpired = new("INVITATION_EXPIRED", "The invitation has expired.");

    // Something the command relies on is missing.
    public static readonly FailureReason ProfileRequired = new(
        "PROFILE_REQUIRED",
        "Ensure the required role profile first."
    );
    public static readonly FailureReason OwnProfileRequired = new(
        "PROFILE_REQUIRED",
        "Ensure your own role profile in User Management first."
    );

    // A dependency did not answer, or the outcome is not known yet.
    public static readonly FailureReason DependencyUnavailable = new(
        "DEPENDENCY_UNAVAILABLE",
        "A required dependency is unavailable."
    );
    public static readonly FailureReason ActivationIntegrationNotReady = new(
        "ACTIVATION_INTEGRATION_NOT_READY",
        "Scheduling eligibility coordination is not available."
    );
    public static readonly FailureReason OutcomeUnknown = new(
        "OUTCOME_UNKNOWN",
        "The operation has not been finalized."
    );
    public static readonly FailureReason AcceptanceUnverified = new(
        "OUTCOME_UNKNOWN",
        "The accepting outcome cannot be verified."
    );
    public static readonly FailureReason AcceptanceNotFinalized = new(
        "OUTCOME_UNKNOWN",
        "The accepting outcome has not been finalized."
    );

    /// <summary>
    /// The refusal a rejected operation recorded, answered again when the same operation is repeated. An operation
    /// rejected without a code is a broken business rule.
    /// </summary>
    public static FailureReason RecordedRejection(string? code)
    {
        return new FailureReason(code ?? "BUSINESS_RULE_REJECTED", "The command conflicts with current state.");
    }
}
