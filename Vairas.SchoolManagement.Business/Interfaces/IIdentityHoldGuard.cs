namespace Vairas.SchoolManagement.Business.Interfaces;

public interface IIdentityHoldGuard
{
    /// <summary>
    /// Refuses when the identity of the learner of any of the enrollments is on hold. Only an administrator is told
    /// that an identity is unresolved; anyone else is simply denied. Runs inside the transaction of the school.
    /// </summary>
    Task RequireNoneAsync(Guid[] enrollments, bool administrator, CancellationToken ct);
}
