using Comandas.Orders.Domain.Catalog;
using Comandas.Orders.Domain.Orders;
using Comandas.Orders.Infrastructure.Persistence.Configurations;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Orders.Infrastructure.Persistence;

/// <summary>
/// EF Core session over the Orders database. Mapping lives in one IEntityTypeConfiguration per entity
/// (see Configurations/), not in the domain classes, which stay persistence-ignorant.
/// </summary>
public sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    /// <summary>Local, read-only copy of the menu, kept in sync by Menu's events (step 4.5).</summary>
    public DbSet<CatalogItem> CatalogItems => Set<CatalogItem>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        TouchOrdersWithChangedLines();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        TouchOrdersWithChangedLines();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        // Picks up every IEntityTypeConfiguration<T> in this assembly.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrdersDbContext).Assembly);

        // MassTransit's transactional Outbox tables (step 4.3): messages waiting to be delivered (OutboxMessage,
        // OutboxState) and, for consumers in later steps, messages already processed (InboxState) to ignore duplicates.
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }

    /// <summary>
    /// The aggregate is versioned as a WHOLE through its root's RowVersion. A change to the lines alone would only
    /// produce <c>UPDATE OrderLines</c>, which checks no version, so two waiters editing lines at the same time
    /// would overwrite each other silently. Marking the order as modified adds an <c>UPDATE Orders ... WHERE
    /// RowVersion = @original</c> to the same transaction: it detects the conflict and bumps the version.
    /// </summary>
    /// <remarks>Closes the gap found in step 1.16 (step 2.12). Overridden here, not in the Unit of Work, so that
    /// EVERY save through this context is protected.</remarks>
    private void TouchOrdersWithChangedLines()
    {
        // Entries() runs DetectChanges first, so the states below are up to date.
        var ordersWithChangedLines = ChangeTracker.Entries<OrderLine>()
            .Where(line => line.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(line =>
            {
                var foreignKey = line.Property<Guid>(OrderConfiguration.OrderForeignKey);
                return line.State == EntityState.Added ? foreignKey.CurrentValue : foreignKey.OriginalValue;
            })
            .ToHashSet();

        foreach (var order in ChangeTracker.Entries<Order>())
        {
            if (order.State == EntityState.Unchanged && ordersWithChangedLines.Contains(order.Entity.Id))
            {
                order.State = EntityState.Modified;
            }
        }
    }
}
