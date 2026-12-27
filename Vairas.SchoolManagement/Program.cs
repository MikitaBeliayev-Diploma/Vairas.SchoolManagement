var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddJsonLogging();

// The connection string is read when it is first needed, so a host built for a test can still replace the
// configuration. DatabaseOptionsValidator stops the service at startup when it is missing.
builder
    .Services.AddBusiness()
    .AddPersistence(provider => provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.SchoolManagement)
    .AddApi(builder.Configuration);

var app = builder.Build();

app.UseMiddleware<CorrelationMiddleware>();
app.UseExceptionHandler();
app.UseProblemStatusCodePages();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseAuthentication();
app.UseMiddleware<ReadPreviewDelegationMiddleware>();
app.UseAuthorization();
app.MapControllers();
app.MapServiceHealthChecks();
app.MapOpenApiDocument();

app.Run();

public partial class Program;
