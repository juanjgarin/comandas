using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Application.Orders;
using Comandas.Orders.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Orders.Infrastructure.Persistence.Queries;

/// <summary>
/// EF Core read side (decision D5). Two techniques make reads cheap:
/// <list type="bullet">
/// <item><c>AsNoTracking()</c>: EF keeps no snapshot of the results, because nobody will save them.</item>
/// <item>Projection with <c>Select</c>: the SQL reads only the columns the DTO needs; no aggregate is built.</item>
/// </list>
/// </summary>
/// <remarks>
/// Line totals, subtotal and total are simple arithmetic over the projected columns, done in memory: the
/// columns are stored as value objects (Quantity uses a value converter), which SQL cannot do arithmetic on.
/// It mirrors <see cref="Order.Subtotal"/> and <see cref="Order.Total"/>; integration tests compare both.
/// </remarks>
internal sealed class OrderReadService(OrdersDbContext context) : IOrderReadService
{
    public async Task<OrderDto?> GetByIdAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var rows = await ProjectAsync(context.Orders.Where(order => order.Id == orderId), cancellationToken);
        return rows.SingleOrDefault();
    }

    public async Task<IReadOnlyList<OrderDto>> GetOrdersAsync(
        int? tableNumber, OrderStatus? status, CancellationToken cancellationToken)
    {
        var orders = context.Orders.AsQueryable();

        // Filters are composed only when given: the SQL WHERE contains just the conditions that apply.
        if (tableNumber is { } table)
        {
            orders = orders.Where(order => order.TableNumber == table);
        }

        if (status is { } wantedStatus)
        {
            orders = orders.Where(order => order.Status == wantedStatus); // compared as text in SQL
        }

        // Guid v7 ids are time-ordered in .NET but not in SQL Server's uniqueidentifier sort order,
        // so the list is ordered by table; the id only makes the order deterministic.
        return await ProjectAsync(orders.OrderBy(order => order.TableNumber).ThenBy(order => order.Id), cancellationToken);
    }

    private static async Task<List<OrderDto>> ProjectAsync(IQueryable<Order> orders, CancellationToken cancellationToken)
    {
        var rows = await orders
            .AsNoTracking()
            .Select(order => new OrderRow(
                order.Id,
                order.TableNumber,
                order.Status,
                order.Currency,
                order.Discount != null ? order.Discount.Description : null,
                order.Discount != null ? order.Discount.Amount.Amount : 0m,
                order.Lines
                    .Select(line => new LineRow(line.Id, line.MenuItemId, line.ItemName, line.UnitPrice.Amount, line.Quantity))
                    .ToList()))
            .ToListAsync(cancellationToken);

        return rows.ConvertAll(row => row.ToDto());
    }

    // Shapes of the SQL projection: exactly the columns read, nothing else.
    private sealed record OrderRow(
        Guid Id,
        int TableNumber,
        OrderStatus Status,
        string Currency,
        string? DiscountDescription,
        decimal DiscountAmount,
        List<LineRow> Lines)
    {
        public OrderDto ToDto()
        {
            var lines = Lines.ConvertAll(line => line.ToDto());
            var subtotal = lines.Sum(line => line.LineTotal);

            return new OrderDto(
                Id,
                TableNumber,
                Status.ToString(),
                Currency,
                subtotal,
                DiscountDescription,
                DiscountAmount,
                subtotal - DiscountAmount,
                lines);
        }
    }

    private sealed record LineRow(Guid Id, Guid MenuItemId, string ItemName, decimal UnitPrice, Quantity Quantity)
    {
        public OrderLineDto ToDto() =>
            new(Id, MenuItemId, ItemName, UnitPrice, Quantity.Value, UnitPrice * Quantity.Value);
    }
}
