namespace Vairas.SchoolManagement.Business.Events;

/// <summary>The rights LearningTracking relies on changed with this revision of the school. The property names and their order are the contract with the readers.</summary>
public sealed record SchoolLearningAuthorityChangedEvent(
    Guid SchoolId,
    long SchoolRevision,
    string ChangeKind,
    DateTimeOffset EffectiveAt
);
