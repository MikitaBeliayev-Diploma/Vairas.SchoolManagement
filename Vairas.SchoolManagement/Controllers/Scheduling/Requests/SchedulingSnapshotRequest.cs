namespace Vairas.SchoolManagement.Controllers.Scheduling.Requests;

/// <summary>
/// Authenticated workload asks on behalf of a server-resolved user. Allocating is false when Scheduling only reads
/// or completes an existing lesson; an identity hold (AC-087) blocks new allocations, not those.
/// </summary>
public sealed record SchedulingSnapshotRequest(SchedulingInput Request, Guid ActorUserId, bool Allocating = true);
