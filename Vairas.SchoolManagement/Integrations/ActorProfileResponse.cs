namespace Vairas.SchoolManagement.Integrations;

/// <summary>What User Management answers about the profiles of the person who makes the request.</summary>
public sealed record ActorProfileResponse(
    Guid UserId,
    string Status,
    Guid? StudentId,
    Guid? TeacherId,
    Guid? AdministratorId
);
