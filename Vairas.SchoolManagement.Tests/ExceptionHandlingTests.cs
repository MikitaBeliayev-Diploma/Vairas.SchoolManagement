namespace Vairas.SchoolManagement.Tests;

[TestFixture, Category("Unit")]
public sealed class ExceptionHandlingTests
{
    private static async Task<(int Status, string Body)> Handle(
        Exception exception,
        CancellationToken aborted = default
    )
    {
        var http = new DefaultHttpContext { RequestAborted = aborted };
        http.Response.Body = new MemoryStream();
        await new ApiExceptionHandler(NullLogger<ApiExceptionHandler>.Instance).TryHandleAsync(
            http,
            exception,
            default
        );
        http.Response.Body.Position = 0;
        return (http.Response.StatusCode, await new StreamReader(http.Response.Body).ReadToEndAsync());
    }

    [TestCaseSource(nameof(Categories))]
    public async Task Each_application_category_maps_to_its_http_status_with_the_existing_code(
        (VairasBaseException Exception, int Status) item
    )
    {
        var (status, body) = await Handle(item.Exception);
        Assert.That(status, Is.EqualTo(item.Status));
        Assert.That(body, Does.Contain("\"code\":\"" + item.Exception.Reason.Code + "\""));
    }

    private static FailureReason Reason(string code) => new(code, "The operation could not be completed.");

    private static IEnumerable<(VairasBaseException, int)> Categories() =>
        [
            (new BadRequestException(Reason("VALIDATION_FAILED")), 400),
            (new UnauthorizedException(Reason("SESSION_INVALID")), 401),
            (new ForbiddenException(Reason("ACCESS_DENIED")), 403),
            (new NotFoundException(Reason("NOT_FOUND")), 404),
            (new ConflictException(Reason("REVISION_CONFLICT")), 409),
            (new UnprocessableEntityException(Reason("ASSESSMENT_NOT_READY")), 422),
            (new ServiceUnavailableException(Reason("DEPENDENCY_UNAVAILABLE")), 503),
            (new GoneException(Reason("INVITATION_EXPIRED")), 410),
        ];

    [Test]
    public async Task Unexpected_failures_are_a_generic_500_without_internal_details()
    {
        var (status, body) = await Handle(
            new DbUpdateException(
                "secret-connection-detail",
                new PostgresException(
                    "secret-connection-detail",
                    "ERROR",
                    "ERROR",
                    "23514",
                    constraintName: "operation_resolution_time"
                )
            )
        );
        Assert.That(status, Is.EqualTo(500));
        Assert.That(body, Does.Contain("INTERNAL_ERROR"));
        Assert.That(
            body,
            Does.Not.Contain("secret-connection-detail")
                .And.Not.Contain("operation_resolution_time")
                .And.Not.Contain("23514")
        );
    }

    [Test]
    public async Task A_canceled_request_is_not_reported_as_a_server_error()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var (status, body) = await Handle(new OperationCanceledException(), source.Token);
        Assert.That(body, Is.Empty);
        Assert.That(status, Is.Not.EqualTo(500));
    }

    [Test]
    public async Task Invalid_enrollment_fields_are_named_without_values()
    {
        // US-001 / AC-002: the response identifies the invalid fields and keeps the public VALIDATION_FAILED code.
        var error = Assert.Throws<BadRequestException>(() => SchoolRules.EnrollmentFields(new(Guid.Empty, "   ")))!;
        Assert.That(error.Fields, Is.EqualTo(new[] { "studentId", "licenseCategory" }));
        var (status, body) = await Handle(error);
        Assert.That(status, Is.EqualTo(400));
        Assert.That(
            body,
            Does.Contain("\"code\":\"VALIDATION_FAILED\"").And.Contain("\"fields\":[\"studentId\",\"licenseCategory\"]")
        );
        Assert.That(
            Assert
                .Throws<BadRequestException>(() =>
                    SchoolRules.EnrollmentFields(new(Guid.NewGuid(), new string('B', 21)))
                )!
                .Fields,
            Is.EqualTo(new[] { "licenseCategory" })
        );
        Assert.DoesNotThrow(() => SchoolRules.EnrollmentFields(new(Guid.NewGuid(), "B")));
    }
}
