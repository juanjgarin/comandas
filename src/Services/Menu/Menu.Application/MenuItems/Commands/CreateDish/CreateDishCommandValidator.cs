using Comandas.Menu.Domain.MenuItems;
using FluentValidation;

namespace Comandas.Menu.Application.MenuItems.Commands.CreateDish;

public sealed class CreateDishCommandValidator : AbstractValidator<CreateDishCommand>
{
    public CreateDishCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().Length(MenuItem.NameMinLength, MenuItem.NameMaxLength);
        RuleFor(command => command.Price).GreaterThan(0m);
    }
}
