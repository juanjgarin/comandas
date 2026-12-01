using Comandas.Menu.Application.Abstractions;
using Comandas.Menu.Application.Common;
using Comandas.Menu.Domain.MenuItems;
using Comandas.SharedKernel.Domain;
using Comandas.SharedKernel.ValueObjects;
using MediatR;

namespace Comandas.Menu.Application.MenuItems.Commands.ChangeDishPrice;

public sealed class ChangeDishPriceCommandHandler(IMenuItemRepository menuItems, IUnitOfWork unitOfWork)
    : IRequestHandler<ChangeDishPriceCommand>
{
    public async Task Handle(ChangeDishPriceCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var item = await menuItems.GetByIdAsync(request.MenuItemId, cancellationToken)
            ?? throw NotFoundException.For("Menu item", request.MenuItemId);

        // A combo's price is calculated from its components (Composite): only dishes have a price of their own.
        var dish = item as Dish ?? throw new DomainException($"'{item.Name}' is a combo: its price comes from its components.");

        dish.ChangePrice(Money.Of(request.Price, dish.BasePrice.Currency));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
