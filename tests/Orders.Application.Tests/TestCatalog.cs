using Comandas.Orders.Domain.Catalog;
using Comandas.SharedKernel.ValueObjects;

namespace Comandas.Orders.Application.Tests;

/// <summary>
/// Catalog items for tests, as Menu's events would create and change them (step 4.5: Orders no longer has its own
/// menu model). The extension methods apply a newer snapshot, like a later event from Menu would.
/// </summary>
internal static class TestCatalog
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static CatalogItem Dish(string name, Money price) =>
        CatalogItem.Create(Guid.CreateVersion7(), name, "Dish", price, canBeOrdered: true, isTwoForOneEligible: false, Start);

    public static CatalogItem Combo(string name, Money price) =>
        CatalogItem.Create(Guid.CreateVersion7(), name, "Combo", price, canBeOrdered: true, isTwoForOneEligible: false, Start);

    public static void EnableTwoForOne(this CatalogItem item) => item.Refresh(twoForOne: true);

    public static void DisableTwoForOne(this CatalogItem item) => item.Refresh(twoForOne: false);

    public static void MarkUnavailable(this CatalogItem item) => item.Refresh(canBeOrdered: false);

    public static void MarkAvailable(this CatalogItem item) => item.Refresh(canBeOrdered: true);

    public static void ChangePrice(this CatalogItem item, Money price) => item.ApplyPriceChange(price, item.LastChangedAt.AddSeconds(1));

    public static void Rename(this CatalogItem item, string name) =>
        item.ApplySnapshot(name, item.Kind, item.Price, item.CanBeOrdered, item.IsTwoForOneEligible, item.LastChangedAt.AddSeconds(1));

    private static void Refresh(this CatalogItem item, bool? twoForOne = null, bool? canBeOrdered = null) =>
        item.ApplySnapshot(
            item.Name,
            item.Kind,
            item.Price,
            canBeOrdered ?? item.CanBeOrdered,
            twoForOne ?? item.IsTwoForOneEligible,
            item.LastChangedAt.AddSeconds(1));
}
