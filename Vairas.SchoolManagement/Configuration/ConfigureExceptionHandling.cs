namespace Vairas.SchoolManagement.Configuration;

public static class ConfigureExceptionHandling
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
                problem.Extensions[ApiConstants.ProblemCorrelationIdField] = CorrelationMiddleware.Id(
                    context.HttpContext
                );
                return new BadRequestObjectResult(problem) { ContentTypes = { ApiConstants.ProblemContentType } };
            }
        );
        services.AddProblemDetails();
        services.AddExceptionHandler<ApiExceptionHandler>();
        return services;
    }
}
