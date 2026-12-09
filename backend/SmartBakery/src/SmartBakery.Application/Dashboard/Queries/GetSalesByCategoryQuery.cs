using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Dashboard.Queries;

public sealed record GetSalesByCategoryQuery(DateTime? From = null, DateTime? To = null)
    : IRequest<IReadOnlyList<SalesByCategoryDto>>;

public sealed class GetSalesByCategoryQueryValidator : AbstractValidator<GetSalesByCategoryQuery>
{
    public GetSalesByCategoryQueryValidator()
    {
        RuleFor(q => q.From).Must(value => value is null || value.Value.Kind == DateTimeKind.Utc)
            .WithMessage("{PropertyName} must be expressed in UTC.");
        RuleFor(q => q.To).Must(value => value is null || value.Value.Kind == DateTimeKind.Utc)
            .WithMessage("{PropertyName} must be expressed in UTC.");
        RuleFor(q => q).Must(q => q.From is null || q.To is null || q.From <= q.To)
            .WithMessage("From must be earlier than or equal to To.");
    }
}

/// <summary>Ventas agrupadas por categoría del producto (Docs/Api.md §33).</summary>
public sealed class GetSalesByCategoryQueryHandler(IRepository<Sale> saleRepository, IRepository<Product> productRepository)
    : IRequestHandler<GetSalesByCategoryQuery, IReadOnlyList<SalesByCategoryDto>>
{
    public async Task<IReadOnlyList<SalesByCategoryDto>> Handle(GetSalesByCategoryQuery request, CancellationToken cancellationToken)
    {
        var to = request.To ?? DateTime.UtcNow;
        var from = request.From ?? to.AddDays(-29).Date;

        var sales = await saleRepository.ListAsync(
            s => s.SaleDate >= from && s.SaleDate <= to,
            cancellationToken,
            s => s.Items);

        // Los items solo guardan ProductId; la categoría se resuelve con los
        // productos (un include anidado Items.Product traería todo el catálogo).
        var products = await productRepository.ListAsync(predicate: null, cancellationToken, includes: p => p.Category!);
        var productCategory = products.ToDictionary(p => p.Id, p => p.CategoryId);
        var categoryNames = products
            .GroupBy(p => p.CategoryId)
            .ToDictionary(g => g.Key, g => g.First().Category!.Name);

        var byCategory = sales
            .SelectMany(s => s.Items)
            .GroupBy(i => productCategory[i.ProductId])
            .Select(g => new SalesByCategoryDto(
                CategoryId: g.Key,
                CategoryName: categoryNames[g.Key],
                QuantitySold: g.Sum(i => i.Quantity),
                Revenue: g.Sum(i => i.Subtotal)))
            .OrderByDescending(c => c.Revenue)
            .ToList();

        return byCategory;
    }
}
