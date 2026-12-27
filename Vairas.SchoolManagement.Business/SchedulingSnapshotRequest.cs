using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vairas.SchoolManagement.Business;

/// <summary>Authenticated workload asks on behalf of a server-resolved user.</summary>
/// <param name="Allocating">False when Scheduling only reads or completes an existing lesson; an identity hold (AC-087) blocks new allocations, not those.</param>
public sealed record SchedulingSnapshotRequest(SchedulingInput Request, Guid ActorUserId, bool Allocating = true);
