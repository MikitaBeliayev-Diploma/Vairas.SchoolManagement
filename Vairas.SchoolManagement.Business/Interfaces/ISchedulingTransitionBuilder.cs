namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Describes a change to Scheduling: what it touches and which rosters it leaves.</summary>
public interface ISchedulingTransitionBuilder
{
    Task<SchedulingTransition> BuildTransition(SchoolCoordination row, SchoolChangeRequest r, CancellationToken ct);

    Task<SchoolChangeRequest> MembershipResource(
        Guid school,
        SchoolChangeRequest request,
        SchoolActor actor,
        CancellationToken ct
    );
}
