using Comandas.Orders.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Orders.IntegrationTests.Persistence;

/// <summary>
/// Checks the EF Core model WITHOUT a database: building the model validates every configuration,
/// and the generated CREATE script shows exactly which tables and columns the mapping produces.
/// </summary>
public sealed class OrdersDbContextModelTests
{
    private static readonly string CreateScript = GenerateCreateScript();

    [Theory]
    [InlineData("[Orders]")]
    [InlineData("[OrderLines]")]
    [InlineData("[CatalogItems]")]
    [InlineData("[OutboxMessage]")]
    public void Model_CreatesExpectedTables(string table)
    {
        CreateScript.Should().Contain($"CREATE TABLE {table}");
    }

    [Fact]
    public void Model_HasOnlyTheCatalogCopy_NotTheMenuModel()
    {
        // Step 4.5: the menu (dishes, combos) belongs to the Menu service; Orders keeps a flat, read-only copy.
        CreateScript.Should().NotContain("CREATE TABLE [MenuItems]").And.NotContain("CREATE TABLE [ComboComponents]");
        CreateScript.Should().Contain("[Kind] varchar(20) NOT NULL");
    }

    [Fact]
    public void Model_StoresMoneyAsOwnedColumnsInsideOwnerTable()
    {
        CreateScript.Should().Contain("[UnitPrice] decimal(18,2) NOT NULL");
        CreateScript.Should().Contain("[UnitPriceCurrency] char(3) NOT NULL");
        CreateScript.Should().Contain("[Price] decimal(18,2) NOT NULL", "catalog prices, already calculated by Menu");
    }

    [Fact]
    public void Model_StoresStatusAsTextAndHasRowVersion()
    {
        CreateScript.Should().Contain("[Status] varchar(20) NOT NULL");
        CreateScript.Should().Contain("[RowVersion] rowversion", "SQL Server fills it on every insert/update");
    }

    [Theory]
    [InlineData("[OrderId] uniqueidentifier NOT NULL")]
    public void Model_ChildRowsCannotBeOrphans(string requiredForeignKey)
    {
        CreateScript.Should().Contain(requiredForeignKey);
    }

    [Fact]
    public void Model_OrderLinesSnapshotTheTwoForOneFlag()
    {
        var orderLinesTable = CreateScript[CreateScript.IndexOf("CREATE TABLE [OrderLines]", StringComparison.Ordinal)..];

        orderLinesTable.Should().Contain("[IsTwoForOneEligible] bit NOT NULL");
    }

    [Theory]
    [InlineData("[DiscountDescription] nvarchar(100) NULL")]
    [InlineData("[DiscountAmount] decimal(18,2) NULL")]
    [InlineData("[DiscountAmountCurrency] char(3) NULL")]
    public void Model_StoresOptionalDiscountAsNullableOwnedColumnsInOrders(string column)
    {
        var ordersTable = CreateScript[CreateScript.IndexOf("CREATE TABLE [Orders]", StringComparison.Ordinal)..];

        ordersTable.Should().Contain(column, "an order without a discount stores NULL in every discount column");
    }

    [Fact]
    public void Model_StoresQuantityAsInt()
    {
        CreateScript.Should().Contain("[Quantity] int NOT NULL");
    }

    private static string GenerateCreateScript()
    {
        // The connection string is never opened: generating the script only needs the provider.
        var options = new DbContextOptionsBuilder<OrdersDbContext>()
            .UseSqlServer("Server=unused;Database=unused")
            .Options;

        using var context = new OrdersDbContext(options);
        return context.Database.GenerateCreateScript();
    }
}
