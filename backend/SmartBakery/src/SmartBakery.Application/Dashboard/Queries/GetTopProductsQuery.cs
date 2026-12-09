using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Dashboard.Queries;

public sealed record GetTopProductsQuery(DateTime? From = null, DateTime? To = null, int Limit = 5)
    : IRequest<IReadOnlyList<TopProductDto>>;

public sealed class GetTopProductsQueryValidator : AbstractValidator<GetTopProductsQuery>
{
    public GetTopProductsQueryValidator()
    {
        RuleFor(q => q.From).Must(value => value is null || value.Value.Kind == DateTimeKind.Utc)
            .WithMessage("{PropertyName} must be expressed in UTC.");
        RuleFor(q => q.To).Must(value => value is null || value.Value.Kind == DateTimeKind.Utc)
            .WithMessage("{PropertyName} must be expressed in UTC.");
        RuleFor(q => q).Must(q => q.From is null || q.To is null || q.From <= q.To)
            .WithMessage("From must be earlier than or equal to To.");
        RuleFor(q => q.Limit).InclusiveBetween(1, 50);
    }
}

/// <summary>Productos con mayor cantidad vendida en el rango (Docs/Api.md §32).</summary>
public sealed class GetTopProductsQueryHandler(IRepository<Sale> saleRepository, IRepository<Product> productRepository)
    : IRequestHandler<GetTopProductsQuery, IReadOnlyList<TopProductDto>>
{
    public async Task<IReadOnlyList<TopProductDto>> Handle(GetTopProductsQuery request, CancellationToken cancellationToken)
    {
        var to = request.To ?? DateTime.UtcNow;
        var from = request.From ?? to.AddDays(-29).Date;

        var sales = await saleRepository.ListAsync(
            s => s.SaleDate >= from && s.SaleDate <= to,
            cancellationToken,
            s => s.Items);

        var products = await productRepository.ListAsync(predicate: null, cancellationToken);
        var productNames = products.ToDictionary(p => p.Id, p => p.Name);

        // Un item cuyo producto ya no existe no rompe el dashboard:
        // simplemente no aparece (solo puede pasar con datos inconsistentes).
        var missing = sales.SelectMany(s => s.Items)
            .Where(i => !productNames.ContainsKey(i.ProductId))
            .Select(i => i.ProductId)
            .Distinct()
            .ToList();
        if (missing.Count > 0)
            throw new InvalidOperationException($"Sales reference products that do not exist: {string.Join(", ", missing)}");

        return [.. sales
            .SelectMany(s => s.Items)
            .GroupBy(i => i.ProductId)
            .Select(g => new TopProductDto(
                ProductId: g.Key,
                ProductName: productNames[g.Key],
                QuantitySold: g.Sum(i => i.Quantity)))
            .OrderByDescending(p => p.QuantitySold)
            .Take(request.Limit)];
    }
}
