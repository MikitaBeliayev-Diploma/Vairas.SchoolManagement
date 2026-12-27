namespace Vairas.SchoolManagement.Business.Dtos;

/// <summary>Safe school metadata.</summary>
public sealed record SchoolDto(Guid SchoolId, string Name, SchoolStatus Status, long Revision);
