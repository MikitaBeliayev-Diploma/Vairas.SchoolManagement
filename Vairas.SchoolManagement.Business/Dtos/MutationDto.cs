namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Committed local mutation and its current authorized representation.</summary>
public sealed record MutationDto<T>(Guid OperationId, T Resource, bool Replayed);
