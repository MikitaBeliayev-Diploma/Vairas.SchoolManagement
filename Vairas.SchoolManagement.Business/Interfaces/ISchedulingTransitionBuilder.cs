namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Describes a change to Scheduling: what it touches and which rosters it leaves.</summary>
public interface ISchedulingTransitionBuilder
{
    Task<SchedulingTransition> BuildAsync(
        SchoolCoordination coordination,
        SchoolChangeCommand request,
        CancellationToken ct
    );

    Task<SchoolChangeCommand> ResolveMembershipResourceAsync(
        Guid school,
        SchoolChangeCommand request,
        SchoolActor actor,
        CancellationToken ct
    );
}
