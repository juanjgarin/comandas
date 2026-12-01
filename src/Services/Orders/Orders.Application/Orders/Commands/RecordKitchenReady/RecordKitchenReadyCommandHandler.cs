using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Domain.Orders;

namespace Comandas.Orders.Application.Orders.Commands.RecordKitchenReady;

public sealed class RecordKitchenReadyCommandHandler(IOrderRepository orders, IUnitOfWork unitOfWork)
    : OrderCommandHandler<RecordKitchenReadyCommand>(orders, unitOfWork)
{
    protected override void Execute(Order order, RecordKitchenReadyCommand command) => order.RecordKitchenReady();
}
