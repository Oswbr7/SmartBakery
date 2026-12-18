using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Infrastructure.Persistence.Configurations;

internal sealed class ProductPriceHistoryConfiguration : IEntityTypeConfiguration<ProductPriceHistory>
{
    public void Configure(EntityTypeBuilder<ProductPriceHistory> builder)
    {
        builder.ToTable("product_price_history");

        builder.HasKey(h => h.Id);
        builder.Property(h => h.OldPrice).HasPrecision(10, 2);
        builder.Property(h => h.NewPrice).HasPrecision(10, 2);

        builder.HasIndex(h => new { h.ProductId, h.ChangedAt });

        builder.HasOne(h => h.Product)
            .WithMany()
            .HasForeignKey(h => h.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
