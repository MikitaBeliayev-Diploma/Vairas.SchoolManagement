namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Checks a requested change against the current state of the school.</summary>
public interface ISchoolChangeValidator
{
    Task ValidateChange(Guid school, SchoolChangeRequest r, Guid actor, DateTimeOffset now, CancellationToken ct);
}
