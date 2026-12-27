namespace Vairas.SchoolManagement.Business.Events;

/// <summary>A student joined a group or left it; the type of the event says which. The property names and their order are the contract with the readers.</summary>
public sealed record StudentGroupChangedEvent(
    Guid SchoolId,
    Guid EnrollmentId,
    Guid GroupId,
    DateTimeOffset EffectiveAt
);
