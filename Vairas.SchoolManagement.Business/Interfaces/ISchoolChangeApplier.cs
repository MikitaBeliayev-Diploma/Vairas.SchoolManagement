namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Writes an agreed change into the rows of the school.</summary>
public interface ISchoolChangeApplier
{
    Task ApplyAsync(
        SchoolCoordination coordination,
        SchoolChangeRequest request,
        LearningCompletionEvidence? completionEvidence,
        CancellationToken ct
    );
}
