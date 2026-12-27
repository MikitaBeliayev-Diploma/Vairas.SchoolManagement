namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Queues the events a change produces for the subscribers.</summary>
public interface ILearningEventWriter
{
    Task QueueAsync(SchoolCoordination coordination, SchoolChangeCommand request, CancellationToken ct);
}
