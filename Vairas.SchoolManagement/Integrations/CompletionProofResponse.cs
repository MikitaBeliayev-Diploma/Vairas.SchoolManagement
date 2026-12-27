namespace Vairas.SchoolManagement.Integrations;

/// <summary>What LearningTracking answers about the evidence that an enrollment was completed.</summary>
public sealed record CompletionProofResponse(
    Guid SnapshotId,
    Guid SchoolId,
    Guid EnrollmentId,
    long DependencyRevision,
    string Kind,
    string Status,
    bool Current
);
