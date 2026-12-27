namespace Vairas.SchoolManagement.Domain.Exceptions;

/// <summary>A dependency did not answer, or the outcome of the operation is not known yet.</summary>
public sealed class ServiceUnavailableException(FailureReason reason, Exception? innerException = null)
    : VairasBaseException(reason, innerException);
