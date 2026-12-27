namespace Vairas.SchoolManagement.Middleware;

/// <summary>
/// Answers every failure of a request as a problem. A refusal of the service gets the status of its kind and names
/// its reason in the title. The code depends on who asked: a public route answers the code of the kind and the code
/// of the reason beside it, an internal route answers the code of the reason, because the calling service acts on
/// it. Anything else, a failure of the database included, is a 500 without details.
/// </summary>
public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        // A client that went away is not a server failure; there is nobody to answer.
        if (exception is OperationCanceledException && http.RequestAborted.IsCancellationRequested)
        {
            logger.LogInformation("Request canceled by the client");
            return true;
        }

        var (status, code, title) = exception switch
        {
            VairasBaseException refusal => (
                refusal.ToStatusCode(),
                http.IsInternalRoute() ? refusal.Reason.Code : refusal.ToErrorCode(),
                refusal.Message
            ),
            _ => (
                StatusCodes.Status500InternalServerError,
                ApiErrorCodes.InternalError,
                ApiConstants.UnexpectedErrorTitle
            ),
        };

        // The whole exception goes to the log; the client only ever sees the status, the code and the title.
        logger.Log(
            status >= StatusCodes.Status500InternalServerError ? LogLevel.Error : LogLevel.Warning,
            exception,
            "Request failed: {Code}, reason {Reason}, correlation {CorrelationId}",
            code,
            (exception as VairasBaseException)?.Reason.Code,
            CorrelationMiddleware.GetId(http)
        );
        var reason = exception is VairasBaseException named && !http.IsInternalRoute() ? named.Reason.Code : null;
        await http.WriteProblemAsync(status, code, title, ct, reason, (exception as BadRequestException)?.Fields);
        return true;
    }
}
