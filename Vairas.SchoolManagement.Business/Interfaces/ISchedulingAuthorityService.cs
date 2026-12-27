namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Tells Scheduling what a caller may do in a school and whom a lesson may involve.</summary>
public interface ISchedulingAuthorityService
{
    Task<SchedulingSnapshotDto> AccessAsync(Guid school, Guid actor, CancellationToken ct);

    Task<SchedulingSnapshotDto> SnapshotAsync(BuildSchedulingSnapshotCommand value, CancellationToken ct);
}
