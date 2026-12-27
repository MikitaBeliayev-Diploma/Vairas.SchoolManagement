namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>School-owned preliminary gaps for one authorized enrollment; no foreign identity or invented legal values.</summary>
public sealed record EnrollmentPlanningInputsDto(Guid EnrollmentId, IReadOnlyList<string> MissingItems);
