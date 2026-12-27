using System.Linq.Expressions;
using Vairas.SchoolManagement.Domain;

namespace Vairas.SchoolManagement.Business;

public interface IUserActivity
{
    Task RequireActiveAsync(Guid userId, CancellationToken ct);
    Task<ProfileBinding> BindingAsync(string kind, Guid profileId, CancellationToken ct);

    /// <summary>Resolve a global user's role identifiers for deactivation reconciliation (profiles.binding.read).</summary>
    Task<UserRoleProfiles> RoleProfilesAsync(Guid userId, CancellationToken ct) =>
        throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);

    /// <summary>Display names of users (profiles.names.read); users unknown to User Management are left out.</summary>
    Task<IReadOnlyList<PersonName>> NamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct) =>
        throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
}
