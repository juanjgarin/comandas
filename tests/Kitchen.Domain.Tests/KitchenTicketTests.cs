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

    [Fact]
    public void Cancel_WhenPending_CancelsAndRecordsTheTime()
    {
        var ticket = NewTicket();

        ticket.Cancel(T0.AddMinutes(3));

        ticket.Status.Should().Be(TicketStatus.Cancelled);
        ticket.CancelledAt.Should().Be(T0.AddMinutes(3));
    }

    [Fact]
    public void Cancel_WhenInPreparation_StopsTheWork()
    {
        var ticket = NewTicket();
        ticket.StartPreparation(T0);

        ticket.Cancel(T0.AddMinutes(1));

        ticket.Status.Should().Be(TicketStatus.Cancelled);
    }

    [Fact]
    public void Cancel_Twice_KeepsTheFirstCancellation()
    {
        var ticket = NewTicket();
        ticket.Cancel(T0.AddMinutes(1));

        ticket.Cancel(T0.AddMinutes(5)); // the same message delivered again

        ticket.CancelledAt.Should().Be(T0.AddMinutes(1));
    }

    [Fact]
    public void Cancel_WhenReady_ThrowsDomainException()
    {
        var ticket = NewTicket();
        ticket.StartPreparation(T0);
        ticket.MarkReady(T0.AddMinutes(10));

        var act = () => ticket.Cancel(T0.AddMinutes(11));

        act.Should().Throw<DomainException>().WithMessage("*already at the pass*");
        ticket.Status.Should().Be(TicketStatus.Ready);
    }

    [Fact]
    public void StartPreparation_WhenCancelled_ThrowsDomainException()
    {
        var ticket = NewTicket();
        ticket.Cancel(T0);

        var act = () => ticket.StartPreparation(T0.AddMinutes(1));

        act.Should().Throw<DomainException>().WithMessage("*Cancelled*");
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
