namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Tells Scheduling what a caller may do in a school and whom a lesson may involve.</summary>
public interface ISchedulingAuthorityService
{
    Task<SchedulingSnapshot> AccessAsync(Guid school, Guid actor, CancellationToken ct);

    Task<SchedulingSnapshot> SnapshotAsync(SchedulingSnapshotRequest value, CancellationToken ct);
}
