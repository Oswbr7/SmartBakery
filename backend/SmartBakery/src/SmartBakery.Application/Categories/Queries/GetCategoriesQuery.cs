using MediatR;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Categories.Queries;

/// <summary>
/// Lista categorías. Sin paginación: es un catálogo pequeño que el frontend
/// usa completo en los selectores. Filtro opcional por estado.
/// </summary>
public sealed record GetCategoriesQuery(bool? IsActive = null) : IRequest<IReadOnlyList<CategoryDto>>;

public sealed class GetCategoriesQueryHandler(IRepository<Category> categoryRepository)
    : IRequestHandler<GetCategoriesQuery, IReadOnlyList<CategoryDto>>
{
    public async Task<IReadOnlyList<CategoryDto>> Handle(GetCategoriesQuery request, CancellationToken cancellationToken)
    {
        var categories = await categoryRepository.ListAsync(
            c => request.IsActive == null || c.IsActive == request.IsActive,
            cancellationToken);

        return [.. categories.OrderBy(c => c.Name).Select(CategoryDto.FromEntity)];
    }
}
