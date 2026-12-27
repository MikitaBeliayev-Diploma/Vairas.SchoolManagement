namespace Vairas.SchoolManagement.Business.Models;

/// <summary>Display name of a user as User Management returns it to School Management (profiles.names.read).</summary>
public sealed record PersonName(Guid UserId, string FirstName, string LastName, Guid? StudentId, Guid? TeacherId);
