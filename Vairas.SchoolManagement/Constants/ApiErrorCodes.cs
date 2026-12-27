namespace Vairas.SchoolManagement.Constants;

/// <summary>
/// Machine-readable codes returned in the <c>code</c> field of a problem response on public routes. A refusal of a
/// service gets the code of its kind (see <c>ExceptionExtensions</c>) and names its reason beside it. The codes of
/// the reasons are data and live in <c>FailureReasons</c>; internal routes answer them to the calling service.
/// </summary>
public static class ApiErrorCodes
{
    public const string AccessDenied = "ACCESS_DENIED";
    public const string AuthenticationRequired = "AUTHENTICATION_REQUIRED";
    public const string BusinessRuleRejected = "BUSINESS_RULE_REJECTED";
    public const string DependencyUnavailable = "DEPENDENCY_UNAVAILABLE";
    public const string HttpError = "HTTP_ERROR";
    public const string InternalError = "INTERNAL_ERROR";
    public const string NotFound = "NOT_FOUND";
    public const string ResourceConflict = "RESOURCE_CONFLICT";
    public const string ResourceGone = "RESOURCE_GONE";
    public const string ValidationFailed = "VALIDATION_FAILED";
}
