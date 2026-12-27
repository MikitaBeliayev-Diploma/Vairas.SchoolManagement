namespace Vairas.SchoolManagement.Security.Actors;

public sealed class SchoolActorFactory(
    IDependencyClient transport,
    IOptions<DependencyOptions> optionsSettings,
    TimeProvider clock
) : ISchoolActorFactory
{
    private readonly DependencyOptions options = optionsSettings.Value;

    public async Task<SchoolActor> CreateAsync(HttpContext http, CancellationToken ct)
    {
        var authenticated = await http.AuthenticateAsync(SecurityConstants.UserScheme);
        var user = authenticated.Principal;
        if (
            !authenticated.Succeeded
            || user is null
            || !Guid.TryParse(user.FindFirstValue(SecurityConstants.SubjectClaim), out var identity)
            || identity == Guid.Empty
            || !Guid.TryParse(user.FindFirstValue(SecurityConstants.SessionIdClaim), out var session)
            || session == Guid.Empty
        )
        {
            throw new UnauthorizedException(FailureReasons.UserSessionTokenRequired);
        }

        var started = clock.GetUtcNow();
        var binding = await transport.SendAsync<Session>(
            options.AuthBaseUrl,
            "internal/v1/sessions/validate",
            new { identityId = identity, sessionId = session },
            null,
            ct
        );
        if (binding.IdentityId != identity || binding.SessionId != session || binding.ValidUntil <= clock.GetUtcNow())
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        if (!binding.Active)
        {
            throw new UnauthorizedException(FailureReasons.SessionNotActive);
        }

        var raw = http.Request.Headers.Authorization.ToString();
        if (!raw.StartsWith(SecurityConstants.BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedException(FailureReasons.BearerTokenRequired);
        }

        var profile = ReadPreviewDelegation.Marked(user)
            ? await transport.SendAsync<SelfProfile>(
                options.UserManagementBaseUrl,
                "internal/v1/profiles/assistant-actor",
                new { identityId = identity, sessionId = session },
                null,
                ct
            )
            : await transport.SendAsync<SelfProfile>(
                options.UserManagementBaseUrl,
                "api/v1/users/me",
                null,
                raw[7..],
                ct
            );
        if (profile.UserId == Guid.Empty || profile.Status != "Active")
        {
            throw new ForbiddenException(FailureReasons.AccessDenied);
        }

        var until = binding.ValidUntil < started.AddSeconds(30) ? binding.ValidUntil : started.AddSeconds(30);
        var actor = new SchoolActor(
            profile.UserId,
            profile.StudentId,
            profile.TeacherId,
            profile.AdministratorId,
            until
        );
        CommandRules.Fresh(actor, clock.GetUtcNow());
        return actor;
    }

    private sealed record Session(bool Active, Guid IdentityId, Guid SessionId, DateTimeOffset ValidUntil);

    private sealed record SelfProfile(
        Guid UserId,
        string Status,
        Guid? StudentId,
        Guid? TeacherId,
        Guid? AdministratorId
    );
}
