namespace Vairas.SchoolManagement.Domain.Exceptions;

/// <summary>The request itself is wrong. <see cref="Fields"/> names the request properties at fault, when they can be named.</summary>
public sealed class BadRequestException(
    FailureReason reason,
    IReadOnlyList<string>? fields = null,
    Exception? innerException = null
) : VairasBaseException(reason, innerException)
{
    public IReadOnlyList<string> Fields { get; } = fields ?? [];
}
