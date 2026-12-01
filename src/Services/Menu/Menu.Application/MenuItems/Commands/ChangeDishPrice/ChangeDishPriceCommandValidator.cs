using FluentValidation;

namespace Comandas.Menu.Application.MenuItems.Commands.ChangeDishPrice;

public sealed class ChangeDishPriceCommandValidator : AbstractValidator<ChangeDishPriceCommand>
{
    public ChangeDishPriceCommandValidator()
    {
        RuleFor(command => command.Price).GreaterThan(0m);
    }
}
