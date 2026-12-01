using Comandas.Contracts.Orders;
using Comandas.Orders.Application.Common.Events;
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
        var orderId = Guid.NewGuid();
        var burgerId = Guid.NewGuid();
        var confirmed = new OrderConfirmedDomainEvent(orderId, 12, [new ConfirmedItem(burgerId, "Burger", 2)]);

        await new PublishOrderConfirmedHandler(_publisher, new FakeTimeProvider(Now))
            .Handle(new BeforeCommitDomainEventNotification<OrderConfirmedDomainEvent>(confirmed), Ct);

        var published = _publisher.Published.Should().ContainSingle().Which.Should().BeOfType<OrderConfirmed>().Subject;
        published.OrderId.Should().Be(orderId);
        published.TableNumber.Should().Be(12);
        published.ConfirmedAt.Should().Be(Now);
        published.Lines.Should().Equal(new OrderConfirmedLine(burgerId, "Burger", 2));
    }
}
