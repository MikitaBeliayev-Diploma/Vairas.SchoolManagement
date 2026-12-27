using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using Vairas.SchoolManagement.Business;
using Vairas.SchoolManagement.Configuration.Options;

namespace Vairas.SchoolManagement.Integrations;

public sealed class SchoolSchedulingClient(
    IHttpClientFactory clients,
    IWorkloadTokens tokens,
    IOptions<SchedulingDependencyOptions> optionsSettings
) : ISchoolSchedulingClient
{
    private readonly SchedulingDependencyOptions options = optionsSettings.Value;
    public bool Enabled => options.Enabled;

    private async Task<T> Send<T>(
        string origin,
        string route,
        object? body,
        CancellationToken ct,
        bool unknownIsMissing = false
    )
    {
        if (!Enabled || !Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != "https")
        {
            throw new ServiceUnavailableException(FailureReasons.ActivationIntegrationNotReady);
        }

        try
        {
            using var message = new HttpRequestMessage(
                body is null ? HttpMethod.Get : HttpMethod.Post,
                new Uri(uri, route)
            );
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.GetAsync(ct));
            if (body is not null)
            {
                message.Content = JsonContent.Create(body, options: CoordinationWire.Json);
            }

            using var result = await clients.CreateClient("dependencies").SendAsync(message, ct);
            if (result.StatusCode == HttpStatusCode.Conflict)
            {
                throw new ConflictException(FailureReasons.SchedulingRejected);
            }
            // AC-006: a group or programme Learning does not know (foreign or absent) is a plain denial, not an outage.
            if (unknownIsMissing && result.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
            {
                throw new NotFoundException(FailureReasons.NotFound);
            }

            if (!result.IsSuccessStatusCode)
            {
                throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
            }

            return await result.Content.ReadFromJsonAsync<T>(CoordinationWire.Json, ct)
                ?? throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }
        catch (Exception e)
            when (e is HttpRequestException or System.Text.Json.JsonException
                || e is OperationCanceledException && !ct.IsCancellationRequested
            )
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }
    }

    public Task<SchedulingTransitionOutcome> PrepareAsync(SchedulingTransition request, CancellationToken ct) =>
        Send<SchedulingTransitionOutcome>(options.BaseUrl, "internal/v1/school-eligibility-operations", request, ct);

    public Task<SchedulingTransitionOutcome> FinishAsync(
        Guid school,
        Guid operation,
        string decision,
        CancellationToken ct
    ) =>
        Send<SchedulingTransitionOutcome>(
            options.BaseUrl,
            $"internal/v1/school-eligibility-operations/{operation:D}/{decision}?schoolId={school:D}",
            new { },
            ct
        );

    public async Task<IReadOnlyList<SchedulingImpact>> ImpactsAsync(
        Guid school,
        string kind,
        Guid target,
        DateTimeOffset from,
        CancellationToken ct
    ) =>
        await Send<SchedulingImpact[]>(
            options.BaseUrl,
            $"internal/v1/schools/{school:D}/lesson-impacts?targetKind={Uri.EscapeDataString(kind)}&targetId={target:D}&from={Uri.EscapeDataString(from.ToString("O"))}",
            null,
            ct
        );

    public async Task ValidateProgrammeAsync(
        Guid school,
        Guid enrollment,
        Guid group,
        Guid programme,
        CancellationToken ct
    )
    {
        var result = await Send<ProgrammeDecision>(
            options.LearningBaseUrl,
            "internal/v1/scheduling/programme-applicability",
            new
            {
                schoolId = school,
                enrollmentId = enrollment,
                groupId = group,
                programVersionId = programme,
            },
            ct,
            unknownIsMissing: true
        );
        if (
            result.SchoolId != school
            || result.EnrollmentId != enrollment
            || result.GroupId != group
            || result.ProgramVersionId != programme
            || result.ValidUntil <= DateTimeOffset.UtcNow
        )
        {
            throw new ServiceUnavailableException(FailureReasons.DependencyUnavailable);
        }

        if (!result.Allowed)
        {
            throw new ConflictException(FailureReasons.ProgrammeNotApplicable);
        }
    }

    private sealed record ProgrammeDecision(
        bool Allowed,
        Guid SchoolId,
        Guid EnrollmentId,
        Guid GroupId,
        Guid ProgramVersionId,
        DateTimeOffset ValidUntil
    );
}
