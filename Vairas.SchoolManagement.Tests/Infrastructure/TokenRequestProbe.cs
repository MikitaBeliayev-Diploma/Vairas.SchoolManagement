namespace Vairas.SchoolManagement.Tests.Infrastructure;

// Trigger token acquisition while the real request middleware's normalized context
// is active. The probe adds no API endpoint and never queries the database.
public sealed class TokenRequestProbe : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use(
                async (http, continuation) =>
                {
                    if (http.Request.Path == "/health/live")
                    {
                        http.Response.OnStarting(async () =>
                            await http
                                .RequestServices.GetRequiredService<IWorkloadTokenProvider>()
                                .GetAsync(http.RequestAborted)
                        );
                    }

                    await continuation();
                }
            );
            next(app);
        };
    }
}
