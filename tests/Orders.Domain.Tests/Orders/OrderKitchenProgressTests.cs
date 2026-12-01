using Comandas.Orders.Domain.Orders;
using Comandas.Orders.Domain.Orders.Events;
using Comandas.SharedKernel.Domain;
using Comandas.SharedKernel.ValueObjects;

namespace Comandas.Orders.Domain.Tests.Orders;

/// <summary>
/// Step 4.8: the kitchen reports its progress through messages that may arrive twice or out of order, so recording
/// that progress is idempotent and catches up when "ready" overtakes "started".
/// </summary>
public sealed class OrderKitchenProgressTests
{
    [Fact]
    public void RecordKitchenStarted_WhenConfirmed_MovesToInPreparation()
    {
        var order = ConfirmedOrder();

        order.RecordKitchenStarted();

        order.Status.Should().Be(OrderStatus.InPreparation);
        order.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<OrderPreparationStartedDomainEvent>();
    }

    [Theory]
    [InlineData(OrderStatus.InPreparation)]
    [InlineData(OrderStatus.Ready)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void RecordKitchenStarted_WhenAlreadyPastOrCancelled_IsIgnored(OrderStatus status)
    {
        var order = OrderIn(status);

        order.RecordKitchenStarted();

        order.Status.Should().Be(status);
        order.DomainEvents.Should().BeEmpty("a fact the order already reflects announces nothing");
    }

    [Fact]
    public void RecordKitchenReady_WhenInPreparation_MovesToReady()
    {
        var order = OrderIn(OrderStatus.InPreparation);

        order.RecordKitchenReady();

        order.Status.Should().Be(OrderStatus.Ready);
        order.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<OrderReadyDomainEvent>();
    }

    [Fact]
    public void RecordKitchenReady_WhenStartedMessageWasLate_CatchesUpThroughInPreparation()
    {
        var order = ConfirmedOrder();

        order.RecordKitchenReady();

        order.Status.Should().Be(OrderStatus.Ready);
        order.DomainEvents.Select(domainEvent => domainEvent.GetType()).Should()
            .Equal(typeof(OrderPreparationStartedDomainEvent), typeof(OrderReadyDomainEvent));
    }

    [Theory]
    [InlineData(OrderStatus.Ready)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void RecordKitchenReady_WhenAlreadyReadyOrCancelled_IsIgnored(OrderStatus status)
    {
        var order = OrderIn(status);

        order.RecordKitchenReady();

        order.Status.Should().Be(status);
        order.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void RecordKitchenStarted_AfterReady_DoesNotMoveBack()
    {
        var order = ConfirmedOrder();
        order.RecordKitchenReady();

        order.RecordKitchenStarted(); // the late "started" finally arrives

        order.Status.Should().Be(OrderStatus.Ready);
    }

    [Fact]
    public void RecordKitchenProgress_WhenNeverConfirmed_ThrowsDomainException()
    {
        var order = OrderIn(OrderStatus.Created);

        var started = order.RecordKitchenStarted;
        var ready = order.RecordKitchenReady;

        started.Should().Throw<DomainException>().WithMessage("*never confirmed*");
        ready.Should().Throw<DomainException>().WithMessage("*never confirmed*");
    }

    private static Order ConfirmedOrder() => OrderIn(OrderStatus.Confirmed);

    /// <summary>An order with one line in the given status, with the events of getting there already cleared.</summary>
    private static Order OrderIn(OrderStatus status)
    {
        var order = Order.Create(1, "EUR");
        order.AddItem(TestCatalog.Dish("Burger", Money.Of(10m, "EUR")), Quantity.One);

        switch (status)
        {
            case OrderStatus.Created:
                break;
            case OrderStatus.Cancelled:
                order.Confirm();
                order.Cancel();
                break;
            default:
                order.Confirm();
                if (status is OrderStatus.InPreparation or OrderStatus.Ready or OrderStatus.Delivered)
                {
                    order.StartPreparation();
                }

                if (status is OrderStatus.Ready or OrderStatus.Delivered)
                {
                    order.MarkReady();
                }

                if (status is OrderStatus.Delivered)
                {
                    order.Deliver();
                }

                break;
        }

        order.ClearDomainEvents();
        return order;
    }
}
