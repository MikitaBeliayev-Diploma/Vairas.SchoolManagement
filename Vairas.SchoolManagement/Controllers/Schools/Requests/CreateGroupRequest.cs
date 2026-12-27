namespace Vairas.SchoolManagement.Controllers.Schools.Requests;

/// <summary>Create an empty group. Category remains an externally owned code.</summary>
public sealed record CreateGroupRequest(string Name, Guid? BranchId = null, string? CategoryCode = null);
