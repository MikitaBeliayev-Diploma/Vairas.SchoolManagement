namespace Vairas.SchoolManagement.Business.Tests.Infrastructure;

/// <summary>
/// The owner of users as a test sees it: a Moq double of <see cref="IUserActivity"/> that answers from what the test
/// put here and remembers whom it was asked about.
/// </summary>
public sealed class TestActivity
{
    private readonly Mock<IUserActivity> activity = new(MockBehavior.Strict);

    public TestActivity()
    {
        activity
            .Setup(x => x.RequireActiveAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid user, CancellationToken _) => RequireActive(user));
        activity
            .Setup(x => x.BindingAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((string _, Guid profile, CancellationToken _) => Binding(profile));
        activity
            .Setup(x => x.NamesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .Returns((IReadOnlyCollection<Guid> users, CancellationToken _) => NamesOf(users));
        activity
            .Setup(x => x.RoleProfilesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid _, CancellationToken _) => RoleProfiles());
    }

    public IUserActivity Object => activity.Object;

    /// <summary>The users whose activity was checked, in the order of the checks.</summary>
    public List<Guid> Calls { get; } = [];
    public HashSet<Guid> Inactive { get; } = [];
    public Dictionary<Guid, ProfileBinding> Bindings { get; } = [];
    public Dictionary<Guid, PersonName> Names { get; } = [];
    public UserRoleProfiles? Profiles { get; set; }

    /// <summary>When set, the owner of users cannot be asked for names.</summary>
    public bool NamesUnavailable { get; set; }

    private Task RequireActive(Guid user)
    {
        Calls.Add(user);
        if (Inactive.Contains(user))
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        return Task.CompletedTask;
    }

    private Task<ProfileBinding> Binding(Guid profile)
    {
        return Task.FromResult(
            Bindings.TryGetValue(profile, out var binding)
                ? binding
                : throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable)
        );
    }

    private Task<IReadOnlyList<PersonName>> NamesOf(IReadOnlyCollection<Guid> users)
    {
        if (NamesUnavailable)
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        return Task.FromResult<IReadOnlyList<PersonName>>(
            users.Where(Names.ContainsKey).Select(x => Names[x]).ToList()
        );
    }

    private Task<UserRoleProfiles> RoleProfiles()
    {
        return Task.FromResult(Profiles ?? throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable));
    }
}
