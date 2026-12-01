using Comandas.Orders.Application.Catalog.Commands.ChangeCatalogItemPrice;
using Comandas.Orders.Application.Catalog.Commands.RemoveCatalogItem;
using Comandas.Orders.Application.Catalog.Commands.SyncCatalogItem;
using Comandas.Orders.Application.Tests.Fakes;
using Comandas.SharedKernel.ValueObjects;

namespace Comandas.Orders.Application.Tests.Catalog;

/// <summary>The use cases behind Menu's events: every one of them is safe to run twice (idempotent).</summary>
public sealed class CatalogSyncHandlerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly InMemoryCatalogRepository _catalog = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sync_NewItem_AddsIt()
    {
        var id = Guid.NewGuid();

        await Sync(id, "Burger", 10m, T0);

        var item = _catalog.All.Should().ContainSingle().Subject;
        item.Id.Should().Be(id, "the catalog keeps Menu's id");
        item.Price.Should().Be(Money.Of(10m, "EUR"));
        _unitOfWork.SaveChangesCalls.Should().Be(1);
    }

    [Fact]
    public async Task Sync_SameMessageTwice_LeavesOneItem()
    {
        var id = Guid.NewGuid();

        await Sync(id, "Burger", 10m, T0);
        await Sync(id, "Burger", 10m, T0);

        _catalog.All.Should().ContainSingle("an upsert, not an insert");
    }

    [Fact]
    public async Task ChangePrice_KnownItem_UpdatesIt_UnknownItem_IsIgnored()
    {
        var id = Guid.NewGuid();
        await Sync(id, "Burger", 10m, T0);
        var handler = new ChangeCatalogItemPriceCommandHandler(_catalog, _unitOfWork);

        await handler.Handle(new ChangeCatalogItemPriceCommand(id, 12m, "EUR", T0.AddMinutes(1)), Ct);
        await handler.Handle(new ChangeCatalogItemPriceCommand(Guid.NewGuid(), 99m, "EUR", T0.AddMinutes(1)), Ct);

        _catalog.All.Should().ContainSingle().Which.Price.Should().Be(Money.Of(12m, "EUR"));
    }

    [Fact]
    public async Task Remove_Twice_IsHarmless()
    {
        var id = Guid.NewGuid();
        await Sync(id, "Burger", 10m, T0);
        var handler = new RemoveCatalogItemCommandHandler(_catalog, _unitOfWork);

        await handler.Handle(new RemoveCatalogItemCommand(id), Ct);
        await handler.Handle(new RemoveCatalogItemCommand(id), Ct);

        _catalog.All.Should().BeEmpty();
    }

    private Task Sync(Guid id, string name, decimal price, DateTimeOffset at) =>
        new SyncCatalogItemCommandHandler(_catalog, _unitOfWork)
            .Handle(new SyncCatalogItemCommand(id, name, "Dish", price, "EUR", true, false, at), Ct);
}
