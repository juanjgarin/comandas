using Comandas.Contracts.Orders;
using Comandas.Orders.Application.Common;
using Comandas.Orders.Application.Common.Events;
using Comandas.Orders.Application.Orders;
using Comandas.Orders.Application.Orders.EventHandlers;
using Comandas.Orders.Application.Tests.Fakes;
using Comandas.Orders.Domain.Orders.Events;
using Microsoft.Extensions.Time.Testing;

namespace Comandas.Orders.Application.Tests.Orders.EventHandlers;

public sealed class PublishOrderConfirmedHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 20, 30, 0, TimeSpan.Zero);
    private readonly RecordingIntegrationEventPublisher _publisher = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Handle_PublishesOrderConfirmedWithWhatTheKitchenNeeds()
    {
        var burgerId = Guid.NewGuid();
        var order = new OrderDto(Guid.NewGuid(), 12, "Confirmed", "EUR", 20m, null, 0m, 20m,
            [new OrderLineDto(Guid.NewGuid(), burgerId, "Burger", 10m, 2, 20m)]);

        await Handler(order).Handle(Notification(order.Id), Ct);

        var published = _publisher.Published.Should().ContainSingle().Which.Should().BeOfType<OrderConfirmed>().Subject;
        published.OrderId.Should().Be(order.Id);
        published.TableNumber.Should().Be(12);
        published.ConfirmedAt.Should().Be(Now);
        published.Lines.Should().Equal(new OrderConfirmedLine(burgerId, "Burger", 2));
    }

    [Fact]
    public async Task Handle_UnknownOrder_ThrowsAndPublishesNothing()
    {
        var act = () => Handler().Handle(Notification(Guid.NewGuid()), Ct);

        await act.Should().ThrowAsync<NotFoundException>();
        _publisher.Published.Should().BeEmpty();
    }

    private PublishOrderConfirmedHandler Handler(params OrderDto[] orders) =>
        new(new FakeOrderReadService(orders), _publisher, new FakeTimeProvider(Now));

    private static DomainEventNotification<OrderConfirmedDomainEvent> Notification(Guid orderId) =>
        new(new OrderConfirmedDomainEvent(orderId, 12));
}
