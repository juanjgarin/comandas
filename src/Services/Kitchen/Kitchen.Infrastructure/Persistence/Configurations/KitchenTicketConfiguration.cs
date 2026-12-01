using Comandas.Kitchen.Domain.Tickets;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Comandas.Kitchen.Infrastructure.Persistence.Configurations;

internal sealed class KitchenTicketConfiguration : IEntityTypeConfiguration<KitchenTicket>
{
    public void Configure(EntityTypeBuilder<KitchenTicket> builder)
    {
        builder.ToTable("Tickets");
        builder.HasKey(ticket => ticket.Id);
        builder.Property(ticket => ticket.Id).ValueGeneratedNever();

        // One ticket per order, enforced by the database too (last line of defense of the idempotent consumer).
        builder.HasIndex(ticket => ticket.OrderId).IsUnique();

        builder.Property(ticket => ticket.Status).HasConversion<string>().HasMaxLength(20).IsUnicode(false);

        // Items are values that belong to the ticket: an owned collection in their own table.
        builder.OwnsMany(ticket => ticket.Items, items =>
        {
            items.ToTable("TicketItems");
            items.WithOwner().HasForeignKey("TicketId");
            items.Property<int>("Id");
            items.HasKey("Id");
            items.Property(item => item.Name).HasMaxLength(100);
        });
        builder.Navigation(ticket => ticket.Items).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(ticket => ticket.DomainEvents);
    }
}
