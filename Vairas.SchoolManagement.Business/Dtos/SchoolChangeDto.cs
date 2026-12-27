namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Accepted durable activation; Pending is never represented as an effective membership.</summary>
public sealed record SchoolChangeDto(Guid OperationId, Guid SchoolId, string State, Guid ResultId, long SchoolRevision);
