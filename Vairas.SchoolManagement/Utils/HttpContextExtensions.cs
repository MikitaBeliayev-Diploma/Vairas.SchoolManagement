namespace Vairas.SchoolManagement.Utils;

public static class HttpContextExtensions
{
    /// <summary>
    /// Writes a problem response in the one format the service uses. Needed outside the exception handler too:
    /// authentication challenges and bare status codes never pass through an exception. The code names the kind of
    /// the refusal; the reason, when the service knows one, names what exactly was refused, so a client that must act
    /// on it does not read the sentence in the title. An invalid request may name the fields that are wrong.
    /// </summary>
    public static async Task WriteProblemAsync(
        this HttpContext http,
        int status,
        string code,
        string title,
        CancellationToken ct = default,
        string? reason = null,
        IReadOnlyList<string>? fields = null
    )
    {
        http.Response.StatusCode = status;
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Instance = http.Request.Path,
        };
        problem.Extensions[ApiConstants.ProblemCodeField] = code;
        problem.Extensions[ApiConstants.ProblemCorrelationIdField] = CorrelationMiddleware.GetId(http);
        if (reason is not null)
        {
            problem.Extensions[ApiConstants.ProblemReasonField] = reason;
        }

        if (fields is { Count: > 0 })
        {
            problem.Extensions[ApiConstants.ProblemFieldsField] = fields;
        }

        await http.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: ApiConstants.ProblemContentType,
            cancellationToken: ct
        );
    }

    /// <summary>Whether the request came to a route other services call.</summary>
    public static bool IsInternalRoute(this HttpContext http)
    {
        return http.Request.Path.StartsWithSegments(ApiConstants.InternalPathPrefix);
    }
}
