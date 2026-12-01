using FluentValidation;
using MediatR;

namespace Comandas.Kitchen.Application.Common.Behaviors;

/// <summary>
/// MediatR pipeline behavior that validates every request before its handler runs.
/// </summary>
/// <remarks>
/// <para>
/// Decorator pattern: it wraps EVERY handler (commands and queries) without any handler knowing about it.
/// Validation is a cross-cutting concern written once, and a new use case only needs its own
/// <see cref="AbstractValidator{T}"/> to be validated (Single Responsibility, Open/Closed).
/// </para>
/// <para>
/// All validators run and ALL their errors are reported together, so the caller can fix every field at once.
/// Requests without validators pass straight through. Step 2.11 turns the exception into a 400 response.
/// </para>
/// </remarks>
internal sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        var failures = new List<FluentValidation.Results.ValidationFailure>();

        foreach (var validator in validators)
        {
            // A fresh validation context per validator: a context accumulates failures, so sharing one would make
            // each validator report the previous validators' errors again (regression test in ValidationBehaviorTests).
            var result = await validator.ValidateAsync(request, cancellationToken);
            failures.AddRange(result.Errors);
        }

        if (failures.Count > 0)
        {
            // The handler is never called: an invalid request cannot reach the domain or the database.
            throw new ValidationException(failures);
        }

        return await next(cancellationToken);
    }
}
