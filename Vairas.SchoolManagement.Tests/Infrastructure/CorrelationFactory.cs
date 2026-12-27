namespace Vairas.SchoolManagement.Tests.Infrastructure;

/// <summary>The API with its real named HTTP client, whose requests end in <see cref="CorrelationCapture"/>.</summary>
public sealed class CorrelationFactory(TestClock clock, CorrelationCapture capture) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseContentRoot(Path.Combine(IntegrationRoot.Path, "Vairas.SchoolManagement"));
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureAppConfiguration(
            (_, config) =>
                config.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:SchoolManagement"] = "Host=localhost;Database=not_accessed;Username=unused",
                        ["Dependencies:AuthBaseUrl"] = "https://authentication.test/",
                        ["Dependencies:UserManagementBaseUrl"] = "https://profiles.test/",
                        ["Dependencies:ClientSecret"] = "synthetic-correlation-test-only",
                        ["Authentication:Authority"] = "https://authentication.test",
                        ["Authentication:Issuer"] = "https://authentication.test",
                    }
                )
        );
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            services.AddHttpClient("dependencies").ConfigurePrimaryHttpMessageHandler(() => capture);
            services.AddSingleton<IStartupFilter, TokenRequestProbe>();
        });
    }
}
