using Comandas.Orders.Domain.Orders;
using FluentValidation;

namespace Comandas.Orders.Application.Orders.Commands.CreateOrder;

/// <summary>
/// Input validation. The limits come from the domain's own constants, so the numbers live in one place; the
/// domain still enforces them too (defense in depth).
/// </summary>
public sealed class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        RuleFor(command => command.TableNumber).InclusiveBetween(Order.MinTableNumber, Order.MaxTableNumber);
    }
}
