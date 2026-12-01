using Comandas.Contracts.Menu;
using Comandas.Menu.Application.Abstractions;
using Comandas.Menu.Application.Common;
using Comandas.SharedKernel.Domain;
using MediatR;

namespace Comandas.Menu.Application.MenuItems.Commands.RemoveMenuItem;

public sealed class RemoveMenuItemCommandHandler(
    IMenuItemRepository menuItems,
    IUnitOfWork unitOfWork,
    IIntegrationEventPublisher publisher,
    TimeProvider clock)
    : IRequestHandler<RemoveMenuItemCommand>
{
    public async Task Handle(RemoveMenuItemCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var menu = await menuItems.GetAllAsync(cancellationToken);
        var item = menu.FirstOrDefault(candidate => candidate.Id == request.MenuItemId)
            ?? throw NotFoundException.For("Menu item", request.MenuItemId);

        // A rule across items, so it is checked here, where the whole menu is known.
        var containingCombo = menu.FirstOrDefault(candidate => candidate.Id != item.Id && candidate.Contains(item));
        if (containingCombo is not null)
        {
            throw new DomainException($"'{item.Name}' is part of the combo '{containingCombo.Name}': remove it from the combo first.");
        }

        menuItems.Remove(item);
        await publisher.PublishAsync(new MenuItemRemoved(item.Id, clock.GetUtcNow()), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
