namespace Vairas.SchoolManagement.Controllers.Common.Responses;

/// <summary>Committed local mutation and its current authorized representation.</summary>
public sealed record MutationResponse<T>(Guid OperationId, T Resource, bool Replayed);
