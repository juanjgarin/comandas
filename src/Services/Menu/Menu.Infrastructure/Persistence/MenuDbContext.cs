using Comandas.Menu.Domain.MenuItems;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Menu.Infrastructure.Persistence;

/// <summary>
/// EF Core session over the Menu database (database per service: no other service reads or writes MenuDb).
/// Mapping lives in one IEntityTypeConfiguration per entity (see Configurations/).
/// </summary>
public sealed class MenuDbContext(DbContextOptions<MenuDbContext> options) : DbContext(options)
{
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MenuDbContext).Assembly);

        // MassTransit's transactional Outbox tables (step 4.5), same as Orders.
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
