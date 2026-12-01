using Comandas.Orders.Domain.Discounts;
using FluentValidation;

namespace Comandas.Orders.Application.Orders.Commands.ApplyOrderDiscount;

public sealed class ApplyOrderDiscountCommandValidator : AbstractValidator<ApplyOrderDiscountCommand>
{
    public ApplyOrderDiscountCommandValidator()
    {
        // Optional: only checked when the waiter asked for a manual percentage.
        RuleFor(command => command.ManualPercentage)
            .GreaterThan(0m)
            .LessThanOrEqualTo(PercentageDiscount.MaxPercentage)
            .When(command => command.ManualPercentage is not null);
    }
}
