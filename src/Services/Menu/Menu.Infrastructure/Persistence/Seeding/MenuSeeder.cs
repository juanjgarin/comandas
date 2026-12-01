using Comandas.Menu.Application.Abstractions;
using Comandas.Menu.Application.MenuItems;
using Comandas.Menu.Domain.MenuItems;
using Comandas.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Menu.Infrastructure.Persistence.Seeding;

/// <summary>
/// Sample menu for development. Built with the DOMAIN factories (Dish.Create, Combo.Create), so seed data
/// goes through exactly the same rules as real data, unlike EF's HasData, which writes raw rows.
/// Idempotent: does nothing if the menu already has items.
/// </summary>
/// <remarks>
/// Seeding also ANNOUNCES each item (MenuItemCreated through the Outbox, in the same transaction), like any item
/// created through the API: otherwise the Orders service's catalog would never learn about the sample menu (step 4.5).
/// That is why it runs as a startup step with the app's services, not as an EF seeding hook.
/// </remarks>
internal static class MenuSeeder
{
    // Must match the "Menu:Currency" setting (default EUR) and the Orders service's currency.
    private const string Currency = "EUR";

    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MenuDbContext>();
        if (await context.MenuItems.AnyAsync(cancellationToken))
        {
            return;
        }

        var publisher = scope.ServiceProvider.GetRequiredService<IIntegrationEventPublisher>();
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
        var menu = BuildMenu();

        context.MenuItems.AddRange(menu);
        foreach (var item in menu)
        {
            await publisher.PublishAsync(MenuItemEvents.Created(item, now), cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static List<MenuItem> BuildMenu()
    {
        var classicBurger = Dish.Create("Classic burger", Euros(9.50m));
        var cheeseburger = Dish.Create("Cheeseburger", Euros(10.50m));
        var veggieBurger = Dish.Create("Veggie burger", Euros(9.90m));
        var fries = Dish.Create("French fries", Euros(3.50m));
        var caesarSalad = Dish.Create("Caesar salad", Euros(7.80m));
        var soda = Dish.Create("Soda", Euros(2.50m));
        var draftBeer = Dish.Create("Draft beer", Euros(3.20m));
        var coffee = Dish.Create("Coffee", Euros(1.80m));
        var brownie = Dish.Create("Brownie", Euros(4.50m));

        // Flagged for the "2-for-1" discount (phase 2).
        soda.EnableTwoForOne();
        draftBeer.EnableTwoForOne();

        var burgerMenu = Combo.Create(
            "Burger menu", 15m, [(classicBurger, Quantity.One), (fries, Quantity.One), (soda, Quantity.One)]);

        var cheeseburgerMenu = Combo.Create(
            "Cheeseburger menu", 15m, [(cheeseburger, Quantity.One), (fries, Quantity.One), (soda, Quantity.One)]);

        // A combo inside a combo: exercises the Composite pattern at two levels.
        var familyPack = Combo.Create(
            "Family pack", 10m, [(burgerMenu, Quantity.Of(2)), (caesarSalad, Quantity.One), (brownie, Quantity.One)]);

        return
        [
            classicBurger, cheeseburger, veggieBurger, fries, caesarSalad, soda, draftBeer, coffee, brownie,
            burgerMenu, cheeseburgerMenu, familyPack,
        ];
    }

    private static Money Euros(decimal amount) => Money.Of(amount, Currency);
}
