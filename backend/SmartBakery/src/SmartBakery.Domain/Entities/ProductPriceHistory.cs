using SmartBakery.Domain.Common;

namespace SmartBakery.Domain.Entities;

/// <summary>
/// Registro histórico de cambios de precio de un producto.
/// Los cambios de precio no afectan las ventas pasadas (SaleItem.UnitPrice),
/// pero quedan auditados aquí.
/// </summary>
public sealed class ProductPriceHistory : Entity, IHasCreatedAt
{
    public Guid ProductId { get; private set; }
    public Product Product { get; private set; } = null!;

    public decimal OldPrice { get; private set; }
    public decimal NewPrice { get; private set; }
    public DateTime ChangedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private ProductPriceHistory() { }

    public static ProductPriceHistory Record(Guid productId, decimal oldPrice, decimal newPrice, DateTime changedAt)
    {
        if (oldPrice <= 0 || newPrice <= 0)
            throw new DomainException("Prices must be greater than zero.");

        return new ProductPriceHistory
        {
            ProductId = Guard.AgainstEmpty(productId, nameof(ProductId)),
            OldPrice = Money.EnsureValidAmount(oldPrice, nameof(OldPrice)),
            NewPrice = Money.EnsureValidAmount(newPrice, nameof(NewPrice)),
            ChangedAt = Guard.AgainstNonUtc(changedAt, nameof(ChangedAt))
        };
    }
}
