using System.Text.Json;
using Comandas.Orders.Application.Common;
using Comandas.SharedKernel.Domain;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Comandas.Orders.API.ErrorHandling;

/// <summary>
/// The ONE place that turns exceptions into HTTP responses, as RFC 9457 ProblemDetails. Error handling is a
/// cross-cutting concern: controllers and handlers just throw, and every client sees the same error shape.
/// </summary>
/// <remarks>
/// <list type="table">
/// <item><term>ValidationException</term><description>400, errors grouped by field</description></item>
/// <item><term>NotFoundException</term><description>404</description></item>
/// <item><term>DomainException</term><description>409: the request conflicts with the order's current state (step 2.11)</description></item>
/// <item><term>ConcurrencyConflictException</term><description>409: someone else changed it first</description></item>
/// <item><term>anything else</term><description>500, logged, with no internal details in the response</description></item>
/// </list>
/// </remarks>
internal sealed partial class ProblemDetailsExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ProblemDetailsExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        var problem = exception switch
        {
            ValidationException validation => ValidationProblem(validation),
            NotFoundException => Problem(StatusCodes.Status404NotFound, "Resource not found", exception.Message),
            DomainException => Problem(StatusCodes.Status409Conflict, "Business rule violated", exception.Message),
            ConcurrencyConflictException => Problem(StatusCodes.Status409Conflict, "Concurrency conflict", exception.Message),
            // Unexpected: the message may contain internals (SQL, paths...), so it is logged, never returned.
            _ => Problem(StatusCodes.Status500InternalServerError, "An unexpected error occurred", detail: null),
        };

        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            // .NET 10 no longer logs exceptions that an IExceptionHandler handles, so the handler logs them itself.
            LogUnexpectedError(logger, exception, httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = problem.Status!.Value; // Always set by the factory methods below.

        // The ProblemDetails service adds the standard "type" link and the "traceId" to find the request in the logs.
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static ProblemDetails Problem(int status, string title, string? detail) =>
        new() { Status = status, Title = title, Detail = detail };

    private static HttpValidationProblemDetails ValidationProblem(ValidationException exception)
    {
        // Same naming as the JSON the client sent ("tableNumber", not "TableNumber"); every message for a field together.
        var errors = exception.Errors
            .GroupBy(error => JsonNamingPolicy.CamelCase.ConvertName(error.PropertyName))
            .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).ToArray());

        return new HttpValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "One or more validation errors occurred.", // same title as ASP.NET's own model-binding 400
        };
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception while processing {Method} {Path}")]
    private static partial void LogUnexpectedError(ILogger logger, Exception exception, string method, PathString path);
}
