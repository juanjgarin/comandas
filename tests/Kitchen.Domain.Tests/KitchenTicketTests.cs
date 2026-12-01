using Comandas.Kitchen.Domain.Tickets;
using Comandas.SharedKernel.Domain;

namespace Comandas.Kitchen.Domain.Tests;

public sealed class KitchenTicketTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_StartsPendingWithItsItems()
    {
        var ticket = NewTicket();

        ticket.Status.Should().Be(TicketStatus.Pending);
        ticket.Items.Should().ContainSingle().Which.Should().Be(TicketItem.Of(BurgerId, "Burger", 2));
        ticket.ReceivedAt.Should().Be(T0);
    }

    [Fact]
    public void Create_WithoutItems_ThrowsDomainException()
    {
        var act = () => KitchenTicket.Create(Guid.NewGuid(), 4, [], T0);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void FullFlow_PendingToInPreparationToReady_RecordsTheTimes()
    {
        var ticket = NewTicket();

        ticket.StartPreparation(T0.AddMinutes(1));
        ticket.MarkReady(T0.AddMinutes(12));

        ticket.Status.Should().Be(TicketStatus.Ready);
        ticket.StartedAt.Should().Be(T0.AddMinutes(1));
        ticket.ReadyAt.Should().Be(T0.AddMinutes(12));
    }

    [Fact]
    public void MarkReady_BeforeStarting_ThrowsDomainException()
    {
        var ticket = NewTicket();

        var act = () => ticket.MarkReady(T0);

        act.Should().Throw<DomainException>().WithMessage("*Pending*");
        ticket.Status.Should().Be(TicketStatus.Pending);
    }

    [Fact]
    public void StartPreparation_Twice_ThrowsDomainException()
    {
        var ticket = NewTicket();
        ticket.StartPreparation(T0);

        var act = () => ticket.StartPreparation(T0);

        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void TicketItem_WithoutPositiveQuantity_ThrowsDomainException(int quantity)
    {
        var act = () => TicketItem.Of(Guid.NewGuid(), "Burger", quantity);

        act.Should().Throw<DomainException>();
    }

    private static readonly Guid BurgerId = Guid.NewGuid();

    private static KitchenTicket NewTicket() =>
        KitchenTicket.Create(Guid.NewGuid(), 4, [TicketItem.Of(BurgerId, "Burger", 2)], T0);
}
