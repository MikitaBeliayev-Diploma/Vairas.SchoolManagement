namespace Vairas.SchoolManagement.Controllers.Schools.Responses;

/// <summary>Safe school metadata.</summary>
public sealed record SchoolResponse(Guid SchoolId, string Name, SchoolStatus Status, long Revision);
