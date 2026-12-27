namespace Vairas.SchoolManagement.Business.Interfaces;

/// <summary>Tells Scheduling who takes part in a lesson and whether they still may.</summary>
public interface ISchedulingEligibilityService
{
    Task<ParticipantsResponse> ParticipantsAsync(
        Guid school,
        Guid group,
        long? revision,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct
    );

    Task<EligibilityResponse> EligibilityAsync(
        Guid school,
        Guid enrollment,
        Guid actor,
        Guid teacher,
        CancellationToken ct
    );
}
