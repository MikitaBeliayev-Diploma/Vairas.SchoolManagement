namespace Vairas.SchoolManagement.Business.Tests.Infrastructure;

/// <summary>Assertions on application errors by category; the HTTP status is derived exactly as the API layer maps it.</summary>
public static class Expect
{
    public static VairasBaseException ThrowsBusinessAsync(Func<Task> action)
    {
        return NUnit.Framework.Assert.CatchAsync<VairasBaseException>(async () => await action())!;
    }

    public static VairasBaseException ThrowsBusiness(Action action)
    {
        return NUnit.Framework.Assert.Catch<VairasBaseException>(() => action())!;
    }

    public static int HttpStatus(this VairasBaseException exception)
    {
        return exception switch
        {
            BadRequestException => 400,
            UnauthorizedException => 401,
            ForbiddenException => 403,
            NotFoundException => 404,
            ConflictException => 409,
            UnprocessableEntityException => 422,
            ServiceUnavailableException => 503,
            GoneException => 410,
            _ => 500,
        };
    }
}
