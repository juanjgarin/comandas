using System.Collections.Concurrent;
using Comandas.Orders.Application.Orders.Commands;
using MediatR;

namespace Comandas.Orders.IntegrationTests.Messaging;

/// <summary>
/// Test-only MediatR behavior: counts how many times a command for each order reaches the pipeline, i.e. how many
/// delivery attempts the retry policy made. Changes nothing.
/// </summary>
internal sealed class AttemptCountingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);
        if (request is IOrderCommand command)
        {
            AttemptCounter.Count(command.OrderId);
        }

        return next(cancellationToken);
    }
}

/// <summary>
/// The counts, outside the generic behavior on purpose: a static field in a generic class exists once PER closed
/// type (one for RecordKitchenReadyCommand, another for ConfirmOrderCommand…).
/// </summary>
internal static class AttemptCounter
{
    private static readonly ConcurrentDictionary<Guid, int> Counts = new();

    public static void Count(Guid orderId) => Counts.AddOrUpdate(orderId, 1, (_, count) => count + 1);

    public static int AttemptsFor(Guid orderId) => Counts.GetValueOrDefault(orderId);
}
