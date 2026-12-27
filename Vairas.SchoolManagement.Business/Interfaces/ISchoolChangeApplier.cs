namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Writes an agreed change into the rows of the school.</summary>
public interface ISchoolChangeApplier
{
    Task ApplyChange(
        SchoolCoordination c,
        SchoolChangeRequest r,
        CancellationToken ct,
        LearningCompletionEvidence? completionEvidence = null
    );
}
