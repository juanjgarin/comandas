namespace Comandas.Orders.IntegrationTests.Api;

/// <summary>
/// One running API per test class (a class fixture), on top of the shared SQL Server (an assembly fixture):
/// starting the app, which also applies migrations and seeding, happens once, not once per test.
/// </summary>
public sealed class OrdersApiFixture(SqlServerFixture database) : IAsyncDisposable
{
    public OrdersApiFactory Factory { get; } = new(database.ConnectionString);

    public SqlServerFixture Database => database;

    public ValueTask DisposeAsync() => Factory.DisposeAsync();
}
