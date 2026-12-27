namespace Vairas.SchoolManagement.Domain.Tests.Exceptions;

[TestFixture, Category("Unit")]
public sealed class ExceptionsTests
{
    private static readonly FailureReason Reason = new("SOME_REASON", "Something was refused.");

    private static IEnumerable<VairasBaseException> EveryKind()
    {
        yield return new BadRequestException(Reason);
        yield return new UnauthorizedException(Reason);
        yield return new ForbiddenException(Reason);
        yield return new NotFoundException(Reason);
        yield return new ConflictException(Reason);
        yield return new GoneException(Reason);
        yield return new UnprocessableEntityException(Reason);
        yield return new ServiceUnavailableException(Reason);
    }

    [TestCaseSource(nameof(EveryKind))]
    public void An_exception_carries_its_reason_and_reads_as_its_sentence(VairasBaseException exception)
    {
        Assert.That(exception.Reason, Is.SameAs(Reason));
        Assert.That(exception.Message, Is.EqualTo("Something was refused."));
    }

    [Test]
    public void There_are_eight_kinds_of_refusal()
    {
        var kinds = typeof(VairasBaseException)
            .Assembly.GetTypes()
            .Where(x => x.IsSubclassOf(typeof(VairasBaseException)))
            .Select(x => x.Name)
            .Order();

        Assert.That(
            kinds,
            Is.EqualTo(
                new[]
                {
                    "BadRequestException",
                    "ConflictException",
                    "ForbiddenException",
                    "GoneException",
                    "NotFoundException",
                    "ServiceUnavailableException",
                    "UnauthorizedException",
                    "UnprocessableEntityException",
                }
            )
        );
    }
}
