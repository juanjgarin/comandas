using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Application.Common.Events;
using Comandas.Orders.Domain.Orders.Events;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Orders.Application.Tests.Events;

/// <summary>
/// Dispatching through the real wiring (AddApplication + MediatR): each domain event reaches the handlers
/// subscribed to ITS type, wrapped in a DomainEventNotification, and the sample logging handler runs.
/// </summary>
public sealed class DomainEventDispatchingTests : IAsyncDisposable
{
    private readonly RecordingReadyHandler _readyHandler = new();
    private readonly ApplicationTestHost _host;

    public DomainEventDispatchingTests()
    {
        _host = new ApplicationTestHost(services =>
            services.AddSingleton<INotificationHandler<DomainEventNotification<OrderReadyDomainEvent>>>(_readyHandler));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private IDomainEventDispatcher Dispatcher => _host.Services.GetRequiredService<IDomainEventDispatcher>();

    [Fact]
    public async Task Dispatch_EventReachesTheHandlersOfItsOwnType()
    {
        var orderId = Guid.NewGuid();

        await Dispatcher.DispatchAsync(
            [new OrderPreparationStartedDomainEvent(orderId), new OrderReadyDomainEvent(orderId, 7)], Ct);

        _readyHandler.Received.Should().ContainSingle()
            .Which.Should().Be(new OrderReadyDomainEvent(orderId, 7), "the Ready handler ignores other event types");
    }

    [Fact]
    public async Task Dispatch_SampleLoggingHandlerRuns()
    {
        var orderId = Guid.NewGuid();

        await Dispatcher.DispatchAsync([new OrderReadyDomainEvent(orderId, 7)], Ct);

        _host.Logs.GetSnapshot().Should().ContainSingle(record => record.Message == $"Order {orderId} for table 7 is ready");
    }

    [Fact]
    public async Task Dispatch_NoEvents_DoesNothing()
    {
        await Dispatcher.DispatchAsync([], Ct);

        _readyHandler.Received.Should().BeEmpty();
        _host.Logs.Count.Should().Be(0);
    }

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    private sealed class RecordingReadyHandler : INotificationHandler<DomainEventNotification<OrderReadyDomainEvent>>
    {
        public List<OrderReadyDomainEvent> Received { get; } = [];

        public Task Handle(DomainEventNotification<OrderReadyDomainEvent> notification, CancellationToken cancellationToken)
        {
            Received.Add(notification.DomainEvent);
            return Task.CompletedTask;
        }
    }
}
