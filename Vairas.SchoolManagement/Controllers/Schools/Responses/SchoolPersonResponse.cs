namespace Vairas.SchoolManagement.Controllers.Schools.Responses;

/// <summary>A person with a membership in the school, as its administrator sees them: name, current school roles and the
/// role identifiers other services refer to. No contacts. Roles is empty for a person whose memberships have all ended.</summary>
public sealed record SchoolPersonResponse(
    Guid UserId,
    string FirstName,
    string LastName,
    string[] Roles,
    Guid? StudentId,
    Guid? TeacherId
);
