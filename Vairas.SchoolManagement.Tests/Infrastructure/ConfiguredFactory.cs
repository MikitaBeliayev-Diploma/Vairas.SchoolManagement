extern alias Authentication;
extern alias UserManagement;

namespace Vairas.SchoolManagement.Tests.Infrastructure;

public sealed class ConfiguredFactory<T>(
    string contentRoot,
    Dictionary<string, string?> config,
    Action<IServiceCollection>? services = null
) : WebApplicationFactory<T>
    where T : class
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseContentRoot(contentRoot);
        builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(config));
        // A service may read its connection string before the host is built; only host settings are visible that early.
        foreach (
            var (key, value) in config.Where(p => p.Key.StartsWith("ConnectionStrings:", StringComparison.Ordinal))
        )
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureLogging(l => l.ClearProviders());
        if (services is not null)
        {
            builder.ConfigureTestServices(services);
        }
    }
}
