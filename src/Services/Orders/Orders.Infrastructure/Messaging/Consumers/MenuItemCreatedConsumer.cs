using Comandas.Contracts.Menu;
using Comandas.Orders.Application.Catalog.Commands.SyncCatalogItem;
using MassTransit;
using MediatR;

namespace Comandas.Orders.Infrastructure.Messaging.Consumers;

/// <summary>
/// Adapter from a RabbitMQ message to an Application use case: the consumer only translates; the rules live in
/// the command handler. Duplicates are discarded by the Inbox (see MessagingRegistration) and the upsert is
/// idempotent anyway.
/// </summary>
internal sealed class MenuItemCreatedConsumer(ISender sender) : IConsumer<MenuItemCreated>
{
    public Task Consume(ConsumeContext<MenuItemCreated> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var message = context.Message;

        return sender.Send(
            new SyncCatalogItemCommand(
                message.MenuItemId,
                message.Name,
                message.Kind,
                message.Price,
                message.Currency,
                message.CanBeOrdered,
                message.IsTwoForOneEligible,
                message.OccurredAt),
            context.CancellationToken);
    }
}
