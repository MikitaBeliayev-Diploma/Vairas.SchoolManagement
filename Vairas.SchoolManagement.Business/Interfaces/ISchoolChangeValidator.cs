namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Checks a requested change against the current state of the school.</summary>
public interface ISchoolChangeValidator
{
    Task ValidateAsync(
        Guid schoolId,
        SchoolChangeRequest request,
        Guid actorUserId,
        DateTimeOffset now,
        CancellationToken ct
    );
}
