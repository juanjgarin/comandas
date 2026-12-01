using Comandas.Kitchen.Domain.Tickets;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Kitchen.Infrastructure.Persistence;

/// <summary>EF Core session over the Kitchen database (database per service).</summary>
public sealed class KitchenDbContext(DbContextOptions<KitchenDbContext> options) : DbContext(options)
{
    public DbSet<KitchenTicket> Tickets => Set<KitchenTicket>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(KitchenDbContext).Assembly);

        // MassTransit's Outbox (publishing) and Inbox (consuming OrderConfirmed only once).
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
