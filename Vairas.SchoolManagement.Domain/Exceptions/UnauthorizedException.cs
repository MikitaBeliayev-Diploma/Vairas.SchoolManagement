namespace Vairas.SchoolManagement.Domain.Exceptions;

/// <summary>The caller is not identified, or the session behind the token is no longer valid.</summary>
public sealed class UnauthorizedException(FailureReason reason, Exception? innerException = null)
    : VairasBaseException(reason, innerException);
