using Comandas.Contracts.Kitchen;
using Comandas.Contracts.Menu;
using Comandas.Orders.Application.Catalog.Commands.ChangeCatalogItemPrice;
using Comandas.Orders.Application.Catalog.Commands.RemoveCatalogItem;
using Comandas.Orders.Application.Catalog.Commands.SyncCatalogItem;
using Comandas.Orders.Application.Orders.Commands.RecordKitchenReady;
using Comandas.Orders.Application.Orders.Commands.RecordKitchenStarted;
using Comandas.Orders.Infrastructure.Messaging.Consumers;
using MassTransit;
using MassTransit.Testing;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Orders.IntegrationTests.Messaging;

/// <summary>
/// Step 4.12, the fastest layer of messaging tests: each consumer alone on MassTransit's in-memory harness, with
/// MediatR replaced by a recorder. No database, no broker: only "this message becomes this command".
/// The end-to-end layer (Api/CatalogSyncTests, Api/KitchenProgressTests) covers the rest of the trip.
/// </summary>
public sealed class ConsumerTranslationTests : IAsyncLifetime
{
    private static readonly DateTimeOffset At = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly RecordingSender _sender = new();
    private ServiceProvider _provider = null!; // Set in InitializeAsync, before any test.
    private ITestHarness _harness = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _provider = new ServiceCollection()
            .AddSingleton<ISender>(_sender)
            .AddMassTransitTestHarness(bus =>
            {
                bus.AddConsumer<MenuItemCreatedConsumer>();
                bus.AddConsumer<MenuItemPriceChangedConsumer>();
                bus.AddConsumer<MenuItemRemovedConsumer>();
                bus.AddConsumer<OrderPreparationStartedConsumer>();
                bus.AddConsumer<OrderReadyConsumer>();
            })
            .BuildServiceProvider(validateScopes: true);
        _harness = _provider.GetRequiredService<ITestHarness>();
        await _harness.Start();
    }

    public async ValueTask DisposeAsync() => await _provider.DisposeAsync();

    [Fact]
    public async Task MenuItemCreated_BecomesSyncCatalogItem()
    {
        var id = Guid.NewGuid();

        await PublishAndWaitAsync(new MenuItemCreated(id, "Paella", "Dish", 14.5m, "EUR", true, false, At));

        _sender.Sent.Should().ContainSingle().Which.Should()
            .Be(new SyncCatalogItemCommand(id, "Paella", "Dish", 14.5m, "EUR", true, false, At));
    }

    [Fact]
    public async Task MenuItemPriceChanged_BecomesChangeCatalogItemPrice()
    {
        var id = Guid.NewGuid();

        await PublishAndWaitAsync(new MenuItemPriceChanged(id, 9.75m, "EUR", At));

        _sender.Sent.Should().ContainSingle().Which.Should().Be(new ChangeCatalogItemPriceCommand(id, 9.75m, "EUR", At));
    }

    [Fact]
    public async Task MenuItemRemoved_BecomesRemoveCatalogItem()
    {
        var id = Guid.NewGuid();

        await PublishAndWaitAsync(new MenuItemRemoved(id, At));

        _sender.Sent.Should().ContainSingle().Which.Should().Be(new RemoveCatalogItemCommand(id));
    }

    [Fact]
    public async Task OrderPreparationStarted_BecomesRecordKitchenStarted()
    {
        var orderId = Guid.NewGuid();

        await PublishAndWaitAsync(new OrderPreparationStarted(orderId, At));

        _sender.Sent.Should().ContainSingle().Which.Should().Be(new RecordKitchenStartedCommand(orderId));
    }

    [Fact]
    public async Task OrderReady_BecomesRecordKitchenReady()
    {
        var orderId = Guid.NewGuid();

        await PublishAndWaitAsync(new OrderReady(orderId, 4, At));

        _sender.Sent.Should().ContainSingle().Which.Should().Be(new RecordKitchenReadyCommand(orderId));
    }

    private async Task PublishAndWaitAsync<T>(T message)
        where T : class
    {
        await _harness.Bus.Publish(message, Ct);
        (await _harness.Consumed.Any<T>(Ct)).Should().BeTrue("the consumer must receive the message");
    }
}
