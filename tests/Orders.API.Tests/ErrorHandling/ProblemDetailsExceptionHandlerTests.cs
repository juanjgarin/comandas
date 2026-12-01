using System.Text.Json;
using Comandas.Orders.API.ErrorHandling;
using Comandas.Orders.Application.Common;
using Comandas.SharedKernel.Domain;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Comandas.Orders.API.Tests.ErrorHandling;

/// <summary>
/// The exception -> HTTP mapping, one test per error type. The handler runs against an in-memory HttpContext
/// with the real ProblemDetails service, and the JSON it writes is parsed back.
/// </summary>
public sealed class ProblemDetailsExceptionHandlerTests : IDisposable
{
    private readonly ServiceProvider _services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
    private readonly FakeLogger<ProblemDetailsExceptionHandler> _logger = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ValidationException_Returns400WithErrorsGroupedByCamelCaseField()
    {
        var exception = new ValidationException(
        [
            new ValidationFailure("TableNumber", "'Table Number' must be between 1 and 999."),
            new ValidationFailure("Quantity", "'Quantity' must be between 1 and 99."),
            new ValidationFailure("Quantity", "Another quantity rule."),
        ]);

        var (status, body) = await HandleAsync(exception);

        status.Should().Be(StatusCodes.Status400BadRequest);
        body.GetProperty("title").GetString().Should().Be("One or more validation errors occurred.");
        var errors = body.GetProperty("errors");
        errors.GetProperty("tableNumber").EnumerateArray().Should().ContainSingle();
        errors.GetProperty("quantity").EnumerateArray().Should().HaveCount(2);
    }

    [Fact]
    public async Task NotFoundException_Returns404WithMessage()
    {
        var (status, body) = await HandleAsync(NotFoundException.For("Order", Guid.Empty));

        status.Should().Be(StatusCodes.Status404NotFound);
        body.GetProperty("detail").GetString().Should().StartWith("Order '");
    }

    [Fact]
    public async Task DomainException_Returns409WithTheDomainMessage()
    {
        var (status, body) = await HandleAsync(new DomainException("Cannot confirm an order without lines."));

        status.Should().Be(StatusCodes.Status409Conflict, "decision of step 2.11: the request conflicts with the current state");
        body.GetProperty("title").GetString().Should().Be("Business rule violated");
        body.GetProperty("detail").GetString().Should().Be("Cannot confirm an order without lines.");
    }

    [Fact]
    public async Task ConcurrencyConflictException_Returns409()
    {
        var (status, body) = await HandleAsync(new ConcurrencyConflictException("Changed by someone else."));

        status.Should().Be(StatusCodes.Status409Conflict);
        body.GetProperty("title").GetString().Should().Be("Concurrency conflict");
    }

    [Fact]
    public async Task UnexpectedException_Returns500WithoutInternalsAndLogsIt()
    {
        var exception = new InvalidOperationException("Connection to sql-server-42 failed with password=...");

        var (status, body) = await HandleAsync(exception);

        status.Should().Be(StatusCodes.Status500InternalServerError);
        body.TryGetProperty("detail", out _).Should().BeFalse("internal messages must never reach the client");
        body.GetRawText().Should().NotContain("sql-server-42");
        _logger.LatestRecord.Level.Should().Be(LogLevel.Error);
        _logger.LatestRecord.Exception.Should().BeSameAs(exception);
    }

    [Fact]
    public async Task ExpectedErrors_AreNotLoggedAsErrors()
    {
        await HandleAsync(new DomainException("Rule."));

        _logger.Collector.Count.Should().Be(0, "a 4xx is the client's problem, not an incident");
    }

    [Fact]
    public async Task EveryResponse_HasTypeAndTraceId()
    {
        var (_, body) = await HandleAsync(new DomainException("Rule."));

        body.GetProperty("type").GetString().Should().StartWith("https://");
        body.TryGetProperty("traceId", out _).Should().BeTrue("the traceId links the response to the server logs");
    }

    public void Dispose() => _services.Dispose();

    private async Task<(int Status, JsonElement Body)> HandleAsync(Exception exception)
    {
        var httpContext = new DefaultHttpContext { RequestServices = _services };
        httpContext.Response.Body = new MemoryStream();
        var handler = new ProblemDetailsExceptionHandler(_services.GetRequiredService<IProblemDetailsService>(), _logger);

        var handled = await handler.TryHandleAsync(httpContext, exception, Ct);

        handled.Should().BeTrue();
        httpContext.Response.Body.Position = 0;
        using var json = await JsonDocument.ParseAsync(httpContext.Response.Body, cancellationToken: Ct);
        return (httpContext.Response.StatusCode, json.RootElement.Clone());
    }
}
