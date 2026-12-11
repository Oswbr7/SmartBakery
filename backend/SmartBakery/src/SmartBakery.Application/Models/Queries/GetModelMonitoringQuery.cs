using MediatR;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Models.Queries;

/// <summary>
/// Monitoreo del modelo en producción (Roadmap Fase 12): compara cada
/// predicción pasada contra las unidades realmente vendidas ese día.
/// Los días sin ventas de un producto cuentan como 0 unidades reales.
/// </summary>
public sealed record GetModelMonitoringQuery : IRequest<ModelMonitoringDto>;

public sealed record ModelMonitoringDto(
    int ComparedPredictions,
    int DaysWithSales,
    double? Mae,
    double? Rmse,
    double? MeanError,
    double? WithinOneUnitPercent);

public sealed class GetModelMonitoringQueryHandler(
    IRepository<Prediction> predictionRepository,
    IRepository<Sale> saleRepository)
    : IRequestHandler<GetModelMonitoringQuery, ModelMonitoringDto>
{
    public async Task<ModelMonitoringDto> Handle(GetModelMonitoringQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var predictions = await predictionRepository.ListAsync(p => p.PredictionDate <= today, cancellationToken);

        if (predictions.Count == 0)
            return new ModelMonitoringDto(0, 0, null, null, null, null);

        var minDate = predictions.Min(p => p.PredictionDate);
        var maxDate = predictions.Max(p => p.PredictionDate);

        var from = minDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var to = maxDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var sales = await saleRepository.ListAsync(
            s => s.SaleDate >= from && s.SaleDate < to,
            cancellationToken,
            s => s.Items);

        var actualByProductDay = sales
            .SelectMany(s => s.Items.Select(i => (Day: DateOnly.FromDateTime(s.SaleDate), i.ProductId, i.Quantity)))
            .GroupBy(x => (x.Day, x.ProductId))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

        var errors = predictions
            .Select(p =>
            {
                var actual = actualByProductDay.GetValueOrDefault((p.PredictionDate, p.ProductId), 0);
                return (double)p.PredictedQuantity - actual;
            })
            .ToList();

        var daysWithSales = predictions.Count(p => actualByProductDay.ContainsKey((p.PredictionDate, p.ProductId)));

        return new ModelMonitoringDto(
            ComparedPredictions: predictions.Count,
            DaysWithSales: daysWithSales,
            Mae: Round(errors.Average(Math.Abs)),
            Rmse: Round(Math.Sqrt(errors.Average(e => e * e))),
            MeanError: Round(errors.Average()),
            WithinOneUnitPercent: Round(100.0 * errors.Count(e => Math.Abs(e) <= 1.0) / errors.Count));
    }

    private static double Round(double value) => Math.Round(value, 4);
}
