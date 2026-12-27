namespace Vairas.SchoolManagement.Controllers.Schools.Requests;

/// <summary>Canonical enrollment request; new admissions require Scheduling activation.</summary>
public sealed record CreateEnrollmentRequest(Guid StudentId, string LicenseCategory);
