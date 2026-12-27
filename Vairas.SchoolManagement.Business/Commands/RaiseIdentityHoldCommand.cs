namespace Vairas.SchoolManagement.Business.Commands;

/// <summary>
/// AC-087: an administrator states that the person behind an enrollment is not established: the identity is unverified,
/// ambiguous, or a duplicate of another person is suspected.
/// </summary>
public sealed record RaiseIdentityHoldCommand(string Reason);
