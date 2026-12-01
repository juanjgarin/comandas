using Comandas.Contracts.Menu;
using Comandas.Orders.Application.Catalog.Commands.RemoveCatalogItem;
using MassTransit;
using MediatR;

namespace Comandas.Orders.Infrastructure.Messaging.Consumers;

internal sealed class MenuItemRemovedConsumer(ISender sender) : IConsumer<MenuItemRemoved>
{
    public Task Consume(ConsumeContext<MenuItemRemoved> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return sender.Send(new RemoveCatalogItemCommand(context.Message.MenuItemId), context.CancellationToken);
    }
}
