using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Common.Pagination;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Products.Queries;

/// <summary>
/// Lista productos con filtros opcionales y paginación.
/// Ver GET /api/v1/products en Docs/Api.md.
/// </summary>
public sealed record GetProductsQuery(
    int Page = 1,
    int PageSize = 20,
    Guid? CategoryId = null,
    bool? IsActive = null,
    string? Search = null)
    : IRequest<PagedResult<ProductDto>>;

public sealed class GetProductsQueryValidator : AbstractValidator<GetProductsQuery>
{
    public const int MaxPageSize = 100;

    public GetProductsQueryValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, MaxPageSize);
    }
}

public sealed class GetProductsQueryHandler(IRepository<Product> productRepository)
    : IRequestHandler<GetProductsQuery, PagedResult<ProductDto>>
{
    public async Task<PagedResult<ProductDto>> Handle(GetProductsQuery request, CancellationToken cancellationToken)
    {
        var (items, totalCount) = await productRepository.PageAsync(
            predicate: p =>
                (request.CategoryId == null || p.CategoryId == request.CategoryId) &&
                (request.IsActive == null || p.IsActive == request.IsActive) &&
                (request.Search == null || p.Name.Contains(request.Search)),
            orderBy: p => p.Name,
            page: request.Page,
            pageSize: request.PageSize,
            cancellationToken,
            includes: p => p.Category!);

        return new PagedResult<ProductDto>(
            [.. items.Select(ProductDto.FromEntity)],
            request.Page,
            request.PageSize,
            totalCount);
    }
}
