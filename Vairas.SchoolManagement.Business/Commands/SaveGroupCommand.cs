namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>Create an empty group. Category remains an externally owned code.</summary>
public sealed record SaveGroupCommand(string Name, Guid? BranchId = null, string? CategoryCode = null);
