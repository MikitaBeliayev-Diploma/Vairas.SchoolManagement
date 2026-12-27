namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Authenticated workload asks on behalf of a server-resolved user.</summary>
/// <param name="Allocating">False when Scheduling only reads or completes an existing lesson; an identity hold (AC-087) blocks new allocations, not those.</param>
public sealed record BuildSchedulingSnapshotCommand(LessonPlacement Request, Guid ActorUserId, bool Allocating = true);
