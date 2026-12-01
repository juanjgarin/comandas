using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Domain.Orders;

namespace Comandas.Orders.Application.Orders.Commands.RecordKitchenStarted;

public sealed class RecordKitchenStartedCommandHandler(IOrderRepository orders, IUnitOfWork unitOfWork)
    : OrderCommandHandler<RecordKitchenStartedCommand>(orders, unitOfWork)
{
    protected override void Execute(Order order, RecordKitchenStartedCommand command) => order.RecordKitchenStarted();
}
