namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>The events waiting to be sent to the subscribers.</summary>
public interface ILearningOutboxRepository
{
    void Add(SchoolLearningOutbox message);
}
