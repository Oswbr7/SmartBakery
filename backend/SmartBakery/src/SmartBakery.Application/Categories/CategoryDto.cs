using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Categories;

public sealed record CategoryDto(Guid Id, string Name, string? Description, bool IsActive)
{
    public static CategoryDto FromEntity(Category category) =>
        new(category.Id, category.Name, category.Description, category.IsActive);
}
