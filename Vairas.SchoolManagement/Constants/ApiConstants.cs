namespace Vairas.SchoolManagement.Constants;

/// <summary>Names that are part of the HTTP contract: headers, path prefixes, problem fields and problem titles.</summary>
public static class ApiConstants
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    public const string CorrelationIdHeader = "X-Correlation-ID";

    /// <summary>On an internal route a workload passes the token of the user it acts for in this header.</summary>
    public const string DelegatedAuthorizationHeader = "X-User-Authorization";

    /// <summary>The HTTP client every call to another service goes through.</summary>
    public const string DependencyHttpClient = "dependencies";

    /// <summary>Routes other services call. They answer the code of the reason; public routes answer the code of its kind.</summary>
    public const string InternalPathPrefix = "/internal";

    public const string ProblemContentType = "application/problem+json";
    public const string ProblemCodeField = "code";
    public const string ProblemCorrelationIdField = "correlationId";
    public const string ProblemReasonField = "reason";
    public const string ProblemFieldsField = "fields";

    public const string InvalidRequestTitle = "The request is invalid.";
    public const string RequestNotCompletedTitle = "The request could not be completed.";
    public const string AuthenticationRequiredTitle = "Authentication required.";
    public const string AccessDeniedTitle = "Access denied.";
    public const string UnexpectedErrorTitle = "An unexpected error occurred.";
}
