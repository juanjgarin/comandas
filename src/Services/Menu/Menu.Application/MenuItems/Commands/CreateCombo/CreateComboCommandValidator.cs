using Comandas.Menu.Domain.MenuItems;
using FluentValidation;

namespace Comandas.Menu.Application.MenuItems.Commands.CreateCombo;

public sealed class CreateComboCommandValidator : AbstractValidator<CreateComboCommand>
{
    public CreateComboCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().Length(MenuItem.NameMinLength, MenuItem.NameMaxLength);
        RuleFor(command => command.DiscountPercentage).GreaterThanOrEqualTo(0m).LessThan(100m);
        RuleFor(command => command.Components).NotEmpty();
        RuleForEach(command => command.Components).ChildRules(component =>
        {
            component.RuleFor(c => c.MenuItemId).NotEmpty();
            component.RuleFor(c => c.Quantity).InclusiveBetween(Quantity.Min, Quantity.Max);
        });
    }
}
