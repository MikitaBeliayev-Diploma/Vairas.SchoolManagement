namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Queues the events a change produces for the subscribers.</summary>
public interface ILearningEventWriter
{
    Task QueueLearningEvents(SchoolCoordination coordination, SchoolChangeRequest request, CancellationToken ct);
}
