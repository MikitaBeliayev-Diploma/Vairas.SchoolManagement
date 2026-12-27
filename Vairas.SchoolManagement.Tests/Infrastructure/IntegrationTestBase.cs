namespace Vairas.SchoolManagement.Tests.Infrastructure;

/// <summary>A class of integration tests: it works with the environment every such class of the run shares.</summary>
public abstract class IntegrationTestBase
{
    protected IntegrationEnvironment Env { get; private set; } = null!;

    [OneTimeSetUp]
    public async Task UseSharedEnvironmentAsync()
    {
        Env = await SharedTestEnvironment.GetAsync();
    }
}
