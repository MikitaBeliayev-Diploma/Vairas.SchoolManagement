namespace Vairas.SchoolManagement.Integrations;

public sealed class SchoolCoordinationWorker(
    IServiceScopeFactory scopes,
    IOptions<SchedulingDependencyOptions> optionsSettings,
    ILogger<SchoolCoordinationWorker> logger
) : BackgroundService
{
    private readonly SchedulingDependencyOptions options = optionsSettings.Value;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!options.Enabled)
        {
            return;
        }

        while (!ct.IsCancellationRequested)
        {
            try
            {
                foreach (var item in await PendingAsync(ct))
                {
                    try
                    {
                        // Each change is resumed in a scope of its own, so a failed one leaves nothing behind.
                        using var scope = scopes.CreateScope();
                        await scope
                            .ServiceProvider.GetRequiredService<ISchoolChangeCoordinator>()
                            .ResumeAsync(item.SchoolId, item.OperationId, ct);
                    }
                    catch (Exception e) when (!ct.IsCancellationRequested)
                    {
                        logger.LogWarning("School coordination recovery failed with {ExceptionType}", e.GetType().Name);
                    }
                }
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.LogError("School coordination queue failed with {ExceptionType}", e.GetType().Name);
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
    }

    private async Task<IReadOnlyList<(Guid SchoolId, Guid OperationId)>> PendingAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        return await scope
            .ServiceProvider.GetRequiredService<IOperationRepository>()
            .ListPendingCoordinationOfAllSchoolsAsync(ct);
    }
}
