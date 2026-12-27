namespace Vairas.SchoolManagement.Business.Interfaces;

public interface ILearningCompletionClient
{
    Task<LearningCompletionEvidence> RequireCurrentCompletionAsync(Guid school, Guid enrollment, CancellationToken ct);
}
