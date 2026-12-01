using Comandas.Contracts.Menu;
using Comandas.Menu.Application.Abstractions;
using Comandas.Menu.Application.Common;
using Comandas.Menu.Domain.MenuItems;
using Comandas.SharedKernel.Domain;
using Comandas.SharedKernel.ValueObjects;
using MediatR;

namespace Comandas.Menu.Application.MenuItems.Commands.ChangeDishPrice;

public sealed class ChangeDishPriceCommandHandler(
    IMenuItemRepository menuItems,
    IUnitOfWork unitOfWork,
    IIntegrationEventPublisher publisher,
    TimeProvider clock) : IRequestHandler<ChangeDishPriceCommand>
{
    public async Task Handle(ChangeDishPriceCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var menu = await menuItems.GetAllAsync(cancellationToken);
        var item = menu.FirstOrDefault(candidate => candidate.Id == request.MenuItemId)
            ?? throw NotFoundException.For("Menu item", request.MenuItemId);

        // A combo's price is calculated from its components (Composite): only dishes have a price of their own.
        var dish = item as Dish ?? throw new DomainException($"'{item.Name}' is a combo: its price comes from its components.");

        // Every combo that contains the dish (at any depth) changes price too, so compare the whole menu before and
        // after, and announce each item whose price really changed (the dish and its combos).
        var pricesBefore = menu.ToDictionary(candidate => candidate.Id, candidate => candidate.GetPrice());
        dish.ChangePrice(Money.Of(request.Price, dish.BasePrice.Currency));

        var now = clock.GetUtcNow();
        foreach (var changed in menu.Where(candidate => candidate.GetPrice() != pricesBefore[candidate.Id]))
        {
            var price = changed.GetPrice();
            await publisher.PublishAsync(new MenuItemPriceChanged(changed.Id, price.Amount, price.Currency, now), cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
