using Comandas.Orders.Domain.Orders;
using FluentValidation;

namespace Comandas.Orders.Application.Orders.Commands.AddOrderItem;

public sealed class AddOrderItemCommandValidator : AbstractValidator<AddOrderItemCommand>
{
    public AddOrderItemCommandValidator()
    {
        // A missing "menuItemId" in the JSON body arrives as Guid.Empty.
        RuleFor(command => command.MenuItemId).NotEmpty();
        RuleFor(command => command.Quantity).InclusiveBetween(Quantity.Min, Quantity.Max);
    }
}
