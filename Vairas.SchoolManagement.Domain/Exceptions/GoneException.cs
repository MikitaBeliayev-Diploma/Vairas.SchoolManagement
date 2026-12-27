namespace Vairas.SchoolManagement.Domain.Exceptions;

/// <summary>The resource existed but can no longer be used: an invitation past its expiry.</summary>
public sealed class GoneException(FailureReason reason, Exception? innerException = null)
    : VairasBaseException(reason, innerException);
