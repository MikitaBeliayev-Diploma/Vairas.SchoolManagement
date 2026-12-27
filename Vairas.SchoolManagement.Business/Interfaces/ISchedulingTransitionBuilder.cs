namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Describes a change to Scheduling: what it touches and which rosters it leaves.</summary>
public interface ISchedulingTransitionBuilder
{
    Task<SchedulingTransition> BuildAsync(
        SchoolCoordination coordination,
        SchoolChangeRequest request,
        CancellationToken ct
    );

    Task<SchoolChangeRequest> ResolveMembershipResourceAsync(
        Guid school,
        SchoolChangeRequest request,
        SchoolActor actor,
        CancellationToken ct
    );
}
