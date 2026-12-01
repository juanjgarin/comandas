using Comandas.Orders.Application.Abstractions;
using Comandas.SharedKernel.Domain;

namespace Comandas.Orders.IntegrationTests;

/// <summary>Test double: remembers which domain events the Unit of Work dispatched in each phase, and when.</summary>
internal sealed class RecordingDomainEventDispatcher : IDomainEventDispatcher
{
    private readonly List<IDomainEvent> _beforeCommit = [];
    private readonly List<IDomainEvent> _dispatched = [];

    /// <summary>Events dispatched BEFORE the commit (e.g. to write the Outbox).</summary>
    public IReadOnlyList<IDomainEvent> BeforeCommit => _beforeCommit;

    /// <summary>Events dispatched AFTER a successful commit.</summary>
    public IReadOnlyList<IDomainEvent> Dispatched => _dispatched;

    /// <summary>Optional hook to look at the world at after-commit time (e.g. "is the data already saved?").</summary>
    public Func<Task>? OnDispatch { get; init; }

    public Task DispatchBeforeCommitAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        _beforeCommit.AddRange(domainEvents);
        return Task.CompletedTask;
    }

    public async Task DispatchAfterCommitAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        _dispatched.AddRange(domainEvents);

        if (OnDispatch is not null)
        {
            await OnDispatch();
        }
    }
}
