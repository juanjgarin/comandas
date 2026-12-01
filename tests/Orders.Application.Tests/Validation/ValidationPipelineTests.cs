using Comandas.Orders.Application.Orders.Commands.CreateOrder;
using Comandas.Orders.Application.Orders.Queries.GetOrders;
using Comandas.Orders.Domain.Orders;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Orders.Application.Tests.Validation;

/// <summary>
/// The wiring, end to end through MediatR, as registered by the API. Proves an invalid request is rejected
/// before reaching its handler.
/// </summary>
public sealed class ValidationPipelineTests : IAsyncDisposable
{
    private readonly ApplicationTestHost _host = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ISender Sender => _host.Services.GetRequiredService<ISender>();

    [Fact]
    public async Task Send_InvalidCommand_IsRejectedBeforeTheHandler()
    {
        var act = () => Sender.Send(new CreateOrderCommand(TableNumber: 0), Ct);

        await act.Should().ThrowAsync<ValidationException>()
            .Where(exception => exception.Errors.Single().PropertyName == nameof(CreateOrderCommand.TableNumber));
        _host.Orders.All.Should().BeEmpty("the handler never ran");
        _host.UnitOfWork.SaveChangesCalls.Should().Be(0);
    }

    [Fact]
    public async Task Send_ValidCommand_ReachesTheHandler()
    {
        var orderId = await Sender.Send(new CreateOrderCommand(TableNumber: 5), Ct);

        _host.Orders.All.Should().ContainSingle(order => order.Id == orderId);
    }

    [Fact]
    public async Task Send_InvalidQuery_IsRejectedToo()
    {
        var act = () => Sender.Send(new GetOrdersQuery(Status: (OrderStatus)42), Ct);

        await act.Should().ThrowAsync<ValidationException>();
    }

    public ValueTask DisposeAsync() => _host.DisposeAsync();
}
