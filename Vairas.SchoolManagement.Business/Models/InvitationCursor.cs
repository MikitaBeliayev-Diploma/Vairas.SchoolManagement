namespace Vairas.SchoolManagement.Business.Models;

/// <summary>Exclusive ascending keyset boundary, including the cross-school tie breaker.</summary>
public sealed record InvitationCursor(DateTimeOffset Created, Guid School, Guid Id);
