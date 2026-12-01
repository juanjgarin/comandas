using Comandas.Orders.Application.Abstractions;
using Comandas.SharedKernel.Domain;

namespace Comandas.Orders.IntegrationTests;

/// <summary>Test double: remembers which domain events the Unit of Work dispatched, and when.</summary>
internal sealed class RecordingDomainEventDispatcher : IDomainEventDispatcher
{
    private readonly List<IDomainEvent> _dispatched = [];

    public IReadOnlyList<IDomainEvent> Dispatched => _dispatched;

    /// <summary>Optional hook to look at the world at dispatch time (e.g. "is the data already saved?").</summary>
    public Func<Task>? OnDispatch { get; init; }

    public async Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        _dispatched.AddRange(domainEvents);

        if (OnDispatch is not null)
        {
            await OnDispatch();
        }
    }
}
