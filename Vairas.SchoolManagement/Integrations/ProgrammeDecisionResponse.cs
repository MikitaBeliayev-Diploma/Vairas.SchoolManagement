namespace Vairas.SchoolManagement.Integrations;

/// <summary>What Scheduling answers when asked whether a group may follow a programme version.</summary>
public sealed record ProgrammeDecisionResponse(
    bool Allowed,
    Guid SchoolId,
    Guid EnrollmentId,
    Guid GroupId,
    Guid ProgramVersionId,
    DateTimeOffset ValidUntil
);
