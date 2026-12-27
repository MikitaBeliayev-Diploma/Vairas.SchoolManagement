namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Missing planning dependencies; absent providers never imply completeness.</summary>
public sealed record PlanningInputsDto(Guid SchoolId, bool Complete, IReadOnlyList<string> MissingItems)
{
    public IReadOnlyList<EnrollmentPlanningInputsDto> Enrollments { get; init; } = [];
}
