using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Sales;

public sealed record SaleItemDto(
    Guid Id,
    Guid ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal DiscountAmount,
    decimal Subtotal);

public sealed record SaleDto(
    Guid Id,
    DateTime SaleDate,
    Guid UserId,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TotalAmount,
    DateTime CreatedAt,
    IReadOnlyList<SaleItemDto> Items,
    Guid? PromotionId = null,
    string? PromotionName = null)
{
    /// <param name="productNames">Nombres de producto por Id; los items no cargan la navegación Product.</param>
    public static SaleDto FromEntity(Sale sale, IReadOnlyDictionary<Guid, string> productNames, string? promotionName = null) => new(
        sale.Id,
        sale.SaleDate,
        sale.UserId,
        sale.Subtotal,
        sale.DiscountAmount,
        sale.TotalAmount,
        sale.CreatedAt,
        [.. sale.Items.Select(item => new SaleItemDto(
            item.Id,
            item.ProductId,
            productNames.GetValueOrDefault(item.ProductId, string.Empty),
            item.Quantity,
            item.UnitPrice,
            item.DiscountAmount,
            item.Subtotal))],
        sale.PromotionId,
        promotionName);
}

/// <summary>Versión ligera para el listado del historial (sin items).</summary>
public sealed record SaleSummaryDto(
    Guid Id,
    DateTime SaleDate,
    Guid UserId,
    decimal TotalAmount,
    int ItemCount)
{
    public static SaleSummaryDto FromEntity(Sale sale) => new(
        sale.Id,
        sale.SaleDate,
        sale.UserId,
        sale.TotalAmount,
        sale.Items.Count);
}
