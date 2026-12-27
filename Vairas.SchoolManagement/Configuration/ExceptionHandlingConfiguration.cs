namespace Vairas.SchoolManagement.Configuration;

public static class ExceptionHandlingConfiguration
{
    public static IServiceCollection AddExceptionHandling(this IServiceCollection services)
    {
        services.Configure<ApiBehaviorOptions>(options =>
            options.InvalidModelStateResponseFactory = context =>
            {
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = ApiConstants.InvalidRequestTitle,
                    Instance = context.HttpContext.Request.Path,
                };
                problem.Extensions[ApiConstants.ProblemCodeField] = ApiErrorCodes.ValidationFailed;
                problem.Extensions[ApiConstants.ProblemCorrelationIdField] = CorrelationMiddleware.GetId(
                    context.HttpContext
                );
                return new BadRequestObjectResult(problem) { ContentTypes = { ApiConstants.ProblemContentType } };
            }
        );
        services.AddProblemDetails();
        services.AddExceptionHandler<ApiExceptionHandler>();
        return services;
    }

    /// <summary>An error status that was set without a body, such as an unknown path, is answered with a problem too.</summary>
    public static WebApplication UseProblemStatusCodePages(this WebApplication app)
    {
        app.UseStatusCodePages(context =>
            context.HttpContext.WriteProblemAsync(
                context.HttpContext.Response.StatusCode,
                ApiErrorCodes.HttpError,
                ApiConstants.RequestNotCompletedTitle
            )
        );
        return app;
    }
}
