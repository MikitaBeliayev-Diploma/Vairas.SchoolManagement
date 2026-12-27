namespace Vairas.SchoolManagement.Domain.Constants;

/// <summary>
/// The states of a coordinated school change: waiting for Scheduling, applied here, confirmed by Scheduling, being
/// withdrawn from Scheduling, and withdrawn. Committed and Aborted are final.
/// </summary>
public static class CoordinationStates
{
    public const string Pending = "Pending";
    public const string LocalApplied = "LocalApplied";
    public const string Committed = "Committed";
    public const string AbortPending = "AbortPending";
    public const string Aborted = "Aborted";
}
