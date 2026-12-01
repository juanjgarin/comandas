using Comandas.Menu.Application.Abstractions;
using Comandas.Menu.Application.Common;
using Comandas.Menu.Domain.MenuItems;
using MediatR;

namespace Comandas.Menu.Application.MenuItems.Commands.CreateCombo;

public sealed class CreateComboCommandHandler(
    IMenuItemRepository menuItems,
    IUnitOfWork unitOfWork,
    IIntegrationEventPublisher publisher,
    TimeProvider clock)
    : IRequestHandler<CreateComboCommand, Guid>
{
    public async Task<Guid> Handle(CreateComboCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var menu = await menuItems.GetAllAsync(cancellationToken);
        var components = request.Components
            .Select(component => (
                Item: menu.FirstOrDefault(item => item.Id == component.MenuItemId)
                    ?? throw NotFoundException.For("Menu item", component.MenuItemId),
                Quantity: Quantity.Of(component.Quantity)))
            .ToList();

        // The domain enforces the combo rules (minimum units, same currency, no cycles).
        var combo = Combo.Create(request.Name, request.DiscountPercentage, components);

        menuItems.Add(combo);
        await publisher.PublishAsync(MenuItemEvents.Created(combo, clock.GetUtcNow()), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return combo.Id;
    }
}
