namespace Vairas.SchoolManagement.Domain.Constants;

/// <summary>How an operation of the journal ended, as stored in its outcome code.</summary>
public static class OperationOutcomes
{
    public const string Committed = "COMMITTED";
    public const string SchedulingRejected = "SCHEDULING_REJECTED";
    public const string AbortRequested = "ABORT_REQUESTED";
    public const string OperatorAbortRequested = "OPERATOR_ABORT_REQUESTED";
    public const string OperatorAborted = "OPERATOR_ABORTED";
}
