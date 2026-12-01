using Comandas.Orders.Domain.Orders;
using FluentValidation;

namespace Comandas.Orders.Application.Orders.Queries.GetOrders;

/// <summary>Queries go through the same pipeline: a nonsense filter is an input error, not an empty list.</summary>
public sealed class GetOrdersQueryValidator : AbstractValidator<GetOrdersQuery>
{
    public GetOrdersQueryValidator()
    {
        RuleFor(query => query.TableNumber)
            .InclusiveBetween(Order.MinTableNumber, Order.MaxTableNumber)
            .When(query => query.TableNumber is not null);

        // Enum binding accepts any number (e.g. ?status=42); only defined statuses are valid.
        RuleFor(query => query.Status)
            .IsInEnum()
            .When(query => query.Status is not null);
    }
}
