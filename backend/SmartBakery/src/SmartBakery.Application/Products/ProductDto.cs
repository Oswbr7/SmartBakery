using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Products;

/// <summary>
/// Vista de un producto hacia el exterior. La API nunca expone las
/// entidades de dominio directamente.
/// </summary>
public sealed record ProductDto(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    string Name,
    string? Description,
    decimal Price,
    bool IsActive,
    int Stock,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    // Requiere que la navegación Category esté cargada (include).
    public static ProductDto FromEntity(Product product) => new(
        product.Id,
        product.CategoryId,
        product.Category?.Name ?? string.Empty,
        product.Name,
        product.Description,
        product.Price,
        product.IsActive,
        product.Stock,
        product.CreatedAt,
        product.UpdatedAt);
}
