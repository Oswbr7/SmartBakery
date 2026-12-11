using NSubstitute;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Models.Queries;
using SmartBakery.Domain.Entities;

namespace SmartBakery.UnitTests.Models;

public class GetModelMonitoringQueryTests
{
    private readonly IRepository<Prediction> _predictionRepository = Substitute.For<IRepository<Prediction>>();
    private readonly IRepository<Sale> _saleRepository = Substitute.For<IRepository<Sale>>();

    [Fact]
    public async Task Monitoring_ComparesPredictionsAgainstActualSales()
    {
        var product = Product.Create(Guid.NewGuid(), "Pastel de Chocolate", null, 350m);
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));

        var predictions = new List<Prediction>
        {
            Prediction.Create(product.Id, yesterday, 19.0m, Guid.NewGuid()),
            Prediction.Create(product.Id, yesterday.AddDays(1), 10.0m, Guid.NewGuid()),
        };

        // Ventas reales: 18 unidades ayer (error +1), 0 hoy (error +10).
        var sale = Sale.Create(Guid.NewGuid(), yesterday.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(12),
            [new SaleLine(product, 18)]);

        _predictionRepository.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Prediction, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<Prediction, object?>>[]>())
            .Returns(predictions);

        _saleRepository.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Sale, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<Sale, object?>>[]>())
            .Returns([sale]);

        var result = await new GetModelMonitoringQueryHandler(_predictionRepository, _saleRepository)
            .Handle(new GetModelMonitoringQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(2, result.ComparedPredictions);
        Assert.Equal(1, result.DaysWithSales);
        Assert.Equal(5.5, result.Mae);           // (|19-18| + |10-0|) / 2
        Assert.Equal(5.5, result.MeanError);     // (+1 + 10) / 2 → sobreestima
        Assert.Equal(50.0, result.WithinOneUnitPercent);
    }

    [Fact]
    public async Task Monitoring_NoPastPredictions_ReturnsEmptyMetrics()
    {
        _predictionRepository.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Prediction, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<Prediction, object?>>[]>())
            .Returns([]);

        var result = await new GetModelMonitoringQueryHandler(_predictionRepository, _saleRepository)
            .Handle(new GetModelMonitoringQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ComparedPredictions);
        Assert.Null(result.Mae);
    }
}
