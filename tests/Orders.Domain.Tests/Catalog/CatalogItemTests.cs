using Comandas.Orders.Domain.Catalog;
using Comandas.SharedKernel.Domain;
using Comandas.SharedKernel.ValueObjects;

namespace Comandas.Orders.Domain.Tests.Catalog;

/// <summary>The local copy only moves forward in time: late or repeated messages from Menu cannot undo newer data.</summary>
public sealed class CatalogItemTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ApplyPriceChange_Newer_IsApplied()
    {
        var item = Item(10m, T0);

        item.ApplyPriceChange(Money.Of(12m, "EUR"), T0.AddMinutes(1)).Should().BeTrue();

        item.Price.Should().Be(Money.Of(12m, "EUR"));
        item.LastChangedAt.Should().Be(T0.AddMinutes(1));
    }

    [Fact]
    public void ApplyPriceChange_OlderThanTheLastApplied_IsIgnored()
    {
        var item = Item(10m, T0);
        item.ApplyPriceChange(Money.Of(12m, "EUR"), T0.AddMinutes(2));

        // The message from minute 1 arrives late, after the one from minute 2.
        item.ApplyPriceChange(Money.Of(11m, "EUR"), T0.AddMinutes(1)).Should().BeFalse();

        item.Price.Should().Be(Money.Of(12m, "EUR"), "an older change must not overwrite a newer one");
    }

    [Fact]
    public void ApplySnapshot_SameMessageTwice_EndsInTheSameState()
    {
        var item = Item(10m, T0);

        item.ApplySnapshot("Burger", "Dish", Money.Of(10m, "EUR"), true, true, T0).Should().BeTrue();
        item.ApplySnapshot("Burger", "Dish", Money.Of(10m, "EUR"), true, true, T0).Should().BeTrue();

        item.IsTwoForOneEligible.Should().BeTrue("applying a redelivered message is harmless (idempotent)");
    }

    [Fact]
    public void ApplySnapshot_Older_IsIgnored()
    {
        var item = Item(10m, T0.AddMinutes(5));

        item.ApplySnapshot("Old name", "Dish", Money.Of(9m, "EUR"), false, false, T0).Should().BeFalse();

        item.Name.Should().Be("Burger");
        item.CanBeOrdered.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithoutName_ThrowsDomainException(string name)
    {
        var act = () => CatalogItem.Create(Guid.NewGuid(), name, "Dish", Money.Of(1m, "EUR"), true, false, T0);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_WithZeroPrice_ThrowsDomainException()
    {
        var act = () => CatalogItem.Create(Guid.NewGuid(), "Water", "Dish", Money.Zero("EUR"), true, false, T0);

        act.Should().Throw<DomainException>();
    }

    private static CatalogItem Item(decimal price, DateTimeOffset at) =>
        CatalogItem.Create(Guid.NewGuid(), "Burger", "Dish", Money.Of(price, "EUR"), true, false, at);
}
