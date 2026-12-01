using Comandas.Contracts.Menu;
using Comandas.Orders.Application.Catalog.Commands.ChangeCatalogItemPrice;
using MassTransit;
using MediatR;

namespace Comandas.Orders.Infrastructure.Messaging.Consumers;

internal sealed class MenuItemPriceChangedConsumer(ISender sender) : IConsumer<MenuItemPriceChanged>
{
    public Task Consume(ConsumeContext<MenuItemPriceChanged> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var message = context.Message;

        return sender.Send(
            new ChangeCatalogItemPriceCommand(message.MenuItemId, message.Price, message.Currency, message.OccurredAt),
            context.CancellationToken);
    }
}
