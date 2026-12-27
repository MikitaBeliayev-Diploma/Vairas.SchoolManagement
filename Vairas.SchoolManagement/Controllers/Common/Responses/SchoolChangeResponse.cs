namespace Vairas.SchoolManagement.Controllers.Common.Responses;

/// <summary>Accepted durable activation; Pending is never represented as an effective membership.</summary>
public sealed record SchoolChangeResponse(
    Guid OperationId,
    Guid SchoolId,
    string State,
    Guid ResultId,
    long SchoolRevision
);
