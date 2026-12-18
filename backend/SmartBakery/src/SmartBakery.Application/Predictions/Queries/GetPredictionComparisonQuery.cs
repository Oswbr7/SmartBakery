using MediatR;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Predictions.Queries;

public sealed record PredictionComparisonPointDto(DateOnly Date, int ActualQuantity, decimal PredictedQuantity);

public sealed record GetPredictionComparisonQuery(int Days = 14)
    : IRequest<IReadOnlyList<PredictionComparisonPointDto>>;

/// <summary>
/// Serie diaria de unidades vendidas reales vs unidades predichas para los
/// últimos N días (gráfica de monitoreo del Dashboard).
/// </summary>
public sealed class GetPredictionComparisonQueryHandler(
    IRepository<Prediction> predictionRepository,
    IRepository<Sale> saleRepository)
    : IRequestHandler<GetPredictionComparisonQuery, IReadOnlyList<PredictionComparisonPointDto>>
{
    public async Task<IReadOnlyList<PredictionComparisonPointDto>> Handle(GetPredictionComparisonQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = today.AddDays(-(Math.Clamp(request.Days, 1, 90) - 1));

        var fromDateTime = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var toDateTime = today.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var predictions = await predictionRepository.ListAsync(
            p => p.PredictionDate >= from && p.PredictionDate <= today, cancellationToken);
        var sales = await saleRepository.ListAsync(
            s => s.SaleDate >= fromDateTime && s.SaleDate < toDateTime,
            cancellationToken,
            s => s.Items);

        var predictedByDay = predictions
            .GroupBy(p => p.PredictionDate)
            .ToDictionary(g => g.Key, g => g.Sum(p => p.PredictedQuantity));
        var actualByDay = sales
            .GroupBy(s => DateOnly.FromDateTime(s.SaleDate))
            .ToDictionary(g => g.Key, g => g.SelectMany(s => s.Items).Sum(i => i.Quantity));

        var points = new List<PredictionComparisonPointDto>();
        for (var day = from; day <= today; day = day.AddDays(1))
        {
            points.Add(new PredictionComparisonPointDto(
                day,
                actualByDay.GetValueOrDefault(day, 0),
                predictedByDay.GetValueOrDefault(day, 0m)));
        }

        return points;
    }
}
