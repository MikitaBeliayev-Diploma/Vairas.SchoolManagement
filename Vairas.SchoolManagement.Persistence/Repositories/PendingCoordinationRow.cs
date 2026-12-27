namespace Vairas.SchoolManagement.Persistence.Repositories;

/// <summary>A row of the function that lists unfinished coordinated changes across schools.</summary>
internal sealed record PendingCoordinationRow(Guid School, Guid Operation);
