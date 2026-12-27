namespace Vairas.SchoolManagement.Business.Models;

/// <summary>Stable Scheduling coordination receipt.</summary>
public sealed record SchedulingTransitionOutcome(Guid OperationId, Guid SchoolId, string Status, long Revision);
