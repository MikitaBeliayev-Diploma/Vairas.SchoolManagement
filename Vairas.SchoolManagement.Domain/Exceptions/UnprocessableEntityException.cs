namespace Vairas.SchoolManagement.Domain.Exceptions;

/// <summary>The request is well formed but something it relies on is missing.</summary>
public sealed class UnprocessableEntityException(FailureReason reason, Exception? innerException = null)
    : VairasBaseException(reason, innerException);
