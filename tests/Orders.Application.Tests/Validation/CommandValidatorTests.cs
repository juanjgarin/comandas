using Comandas.Orders.Application.Orders.Commands.AddOrderItem;
using Comandas.Orders.Application.Orders.Commands.ApplyOrderDiscount;
using Comandas.Orders.Application.Orders.Commands.ChangeOrderLineQuantity;
using Comandas.Orders.Application.Orders.Commands.CreateOrder;
using Comandas.Orders.Application.Orders.Queries.GetOrders;
using Comandas.Orders.Domain.Orders;
using FluentValidation.TestHelper;

namespace Comandas.Orders.Application.Tests.Validation;

/// <summary>
/// Each validator's rules, with FluentValidation's TestHelper. The limits are the domain's constants, so the
/// edge cases are written against those constants too.
/// </summary>
public sealed class CommandValidatorTests
{
    [Theory]
    [InlineData(Order.MinTableNumber)]
    [InlineData(Order.MaxTableNumber)]
    public void CreateOrder_TableAtTheLimits_IsValid(int tableNumber)
    {
        new CreateOrderCommandValidator().TestValidate(new CreateOrderCommand(tableNumber))
            .ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(Order.MinTableNumber - 1)]
    [InlineData(Order.MaxTableNumber + 1)]
    public void CreateOrder_TableOutOfRange_HasError(int tableNumber)
    {
        new CreateOrderCommandValidator().TestValidate(new CreateOrderCommand(tableNumber))
            .ShouldHaveValidationErrorFor(command => command.TableNumber);
    }

    [Fact]
    public void AddOrderItem_EmptyMenuItemAndBadQuantity_ReportsBothErrors()
    {
        var result = new AddOrderItemCommandValidator()
            .TestValidate(new AddOrderItemCommand(Guid.NewGuid(), Guid.Empty, Quantity.Max + 1));

        result.ShouldHaveValidationErrorFor(command => command.MenuItemId);
        result.ShouldHaveValidationErrorFor(command => command.Quantity);
    }

    [Fact]
    public void AddOrderItem_ValidInput_IsValid()
    {
        new AddOrderItemCommandValidator().TestValidate(new AddOrderItemCommand(Guid.NewGuid(), Guid.NewGuid(), Quantity.Min))
            .ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(Quantity.Min - 1)]
    [InlineData(Quantity.Max + 1)]
    public void ChangeOrderLineQuantity_QuantityOutOfRange_HasError(int quantity)
    {
        new ChangeOrderLineQuantityCommandValidator()
            .TestValidate(new ChangeOrderLineQuantityCommand(Guid.NewGuid(), Guid.NewGuid(), quantity))
            .ShouldHaveValidationErrorFor(command => command.Quantity);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.01)]
    [InlineData(100.0)]
    public void ApplyOrderDiscount_NoOrValidManualPercentage_IsValid(double? percentage)
    {
        new ApplyOrderDiscountCommandValidator()
            .TestValidate(new ApplyOrderDiscountCommand(Guid.NewGuid(), (decimal?)percentage))
            .ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    [InlineData(100.01)]
    public void ApplyOrderDiscount_ManualPercentageOutOfRange_HasError(double percentage)
    {
        new ApplyOrderDiscountCommandValidator()
            .TestValidate(new ApplyOrderDiscountCommand(Guid.NewGuid(), (decimal)percentage))
            .ShouldHaveValidationErrorFor(command => command.ManualPercentage);
    }

    [Fact]
    public void GetOrders_NoFilters_IsValid()
    {
        new GetOrdersQueryValidator().TestValidate(new GetOrdersQuery()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void GetOrders_UndefinedStatusAndBadTable_ReportsBothErrors()
    {
        var result = new GetOrdersQueryValidator().TestValidate(new GetOrdersQuery(0, (OrderStatus)42));

        result.ShouldHaveValidationErrorFor(query => query.TableNumber);
        result.ShouldHaveValidationErrorFor(query => query.Status);
    }
}
