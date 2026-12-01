using Comandas.Menu.Application.Abstractions;
using Comandas.Menu.Application.Common;
using Comandas.Menu.Domain.MenuItems;
using Comandas.SharedKernel.ValueObjects;
using MediatR;
using Microsoft.Extensions.Options;

namespace Comandas.Menu.Application.MenuItems.Commands.CreateDish;

public sealed class CreateDishCommandHandler(
    IMenuItemRepository menuItems,
    IUnitOfWork unitOfWork,
    IIntegrationEventPublisher publisher,
    TimeProvider clock,
    IOptions<MenuOptions> options) : IRequestHandler<CreateDishCommand, Guid>
{
    public async Task<Guid> Handle(CreateDishCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var dish = Dish.Create(request.Name, Money.Of(request.Price, options.Value.Currency));
        if (request.IsTwoForOneEligible)
        {
            dish.EnableTwoForOne();
        }

        menuItems.Add(dish);

        // Written to the Outbox BEFORE the save: the dish and its announcement are committed together (step 4.5).
        await publisher.PublishAsync(MenuItemEvents.Created(dish, clock.GetUtcNow()), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return dish.Id;
    }
}
