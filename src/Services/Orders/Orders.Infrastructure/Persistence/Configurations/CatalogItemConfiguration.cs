using Comandas.Orders.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Comandas.Orders.Infrastructure.Persistence.Configurations;

internal sealed class CatalogItemConfiguration : IEntityTypeConfiguration<CatalogItem>
{
    public void Configure(EntityTypeBuilder<CatalogItem> builder)
    {
        builder.ToTable("CatalogItems");

        builder.HasKey(item => item.Id);

        // The id is Menu's id for the item: never generated here.
        builder.Property(item => item.Id).ValueGeneratedNever();

        builder.Property(item => item.Name).HasMaxLength(CatalogItem.NameMaxLength);
        builder.Property(item => item.Kind).HasMaxLength(CatalogItem.KindMaxLength).IsUnicode(false);

        builder.OwnsOne(item => item.Price, money => money.MapMoney("Price"));
        builder.Navigation(item => item.Price).IsRequired();

        builder.Property(item => item.CanBeOrdered);
        builder.Property(item => item.IsTwoForOneEligible);
        builder.Property(item => item.LastChangedAt);
    }
}
