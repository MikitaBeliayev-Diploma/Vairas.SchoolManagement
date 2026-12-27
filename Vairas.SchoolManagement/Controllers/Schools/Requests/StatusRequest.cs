namespace Vairas.SchoolManagement.Controllers.Schools.Requests;

/// <summary>Eligibility-changing status request, unavailable without coordination.</summary>
public sealed record StatusRequest(long ExpectedRevision, string Status);
