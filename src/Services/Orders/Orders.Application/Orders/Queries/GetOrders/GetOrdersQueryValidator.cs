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

        // A C# enum can hold any number, e.g. (OrderStatus)42. ASP.NET's model binding already rejects ?status=42,
        // but the query may have other callers (a worker, a test): the use case protects itself.
        RuleFor(query => query.Status)
            .IsInEnum()
            .When(query => query.Status is not null);
    }
}
