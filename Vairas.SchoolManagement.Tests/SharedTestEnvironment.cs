namespace Vairas.SchoolManagement.Tests;

/// <summary>
/// One PostgreSQL container and one set of running services for every integration test of the run. It starts with the
/// first class that asks for it, so a run of unit tests alone needs no Docker, and stops when the run ends.
/// </summary>
[SetUpFixture]
public sealed class SharedTestEnvironment
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static IntegrationEnvironment? current;

    public static async Task<IntegrationEnvironment> GetAsync()
    {
        await Gate.WaitAsync();
        try
        {
            if (current is null)
            {
                var environment = new IntegrationEnvironment();
                await environment.StartAsync();
                TestContext.Progress.WriteLine(environment.Version);
                current = environment;
            }

            return current;
        }
        finally
        {
            Gate.Release();
        }
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        if (current is not null)
        {
            await current.DisposeAsync();
            current = null;
        }
    }
}
