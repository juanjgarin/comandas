using Comandas.Orders.Domain.Orders;
using FluentValidation;

namespace Comandas.Orders.Application.Orders.Commands.ChangeOrderLineQuantity;

public sealed class ChangeOrderLineQuantityCommandValidator : AbstractValidator<ChangeOrderLineQuantityCommand>
{
    public ChangeOrderLineQuantityCommandValidator()
    {
        RuleFor(command => command.Quantity).InclusiveBetween(Quantity.Min, Quantity.Max);
    }
}
