using MediatR;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Predictions.Queries;

public sealed record ProductionPlanItemDto(
    Guid ProductId,
    string ProductName,
    int Stock,
    decimal ForecastQuantity,
    decimal RequiredProduction);

public sealed record ProductionPlanDto(int Days, string ModelVersion, IReadOnlyList<ProductionPlanItemDto> Items);

/// <summary>
/// Cruza el pronóstico de demanda (7 días por defecto) contra el stock actual
/// para indicar cuántas unidades hay que hornear de cada producto.
/// </summary>
public sealed record GetProductionPlanQuery(int Days = 7) : IRequest<ProductionPlanDto>;

public sealed class GetProductionPlanQueryHandler(
    IMachineLearningClient mlClient,
    IRepository<Product> productRepository)
    : IRequestHandler<GetProductionPlanQuery, ProductionPlanDto>
{
    public async Task<ProductionPlanDto> Handle(GetProductionPlanQuery request, CancellationToken cancellationToken)
    {
        var forecast = await mlClient.ForecastAsync(request.Days, cancellationToken: cancellationToken);
        var products = await productRepository.ListAsync(predicate: null, cancellationToken);
        var stockById = products.ToDictionary(p => p.Id, p => p.Stock);

        var items = forecast.Products
            .Select(f =>
            {
                var stock = stockById.GetValueOrDefault(f.ProductId, 0);
                return new ProductionPlanItemDto(
                    f.ProductId,
                    f.ProductName,
                    stock,
                    f.TotalQuantity,
                    Math.Max(0m, Math.Ceiling(f.TotalQuantity - stock)));
            })
            .OrderByDescending(i => i.RequiredProduction)
            .ThenByDescending(i => i.ForecastQuantity)
            .ToList();

        return new ProductionPlanDto(request.Days, forecast.ModelVersion, items);
    }
}
