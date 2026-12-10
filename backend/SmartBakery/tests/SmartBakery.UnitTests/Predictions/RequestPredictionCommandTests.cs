using NSubstitute;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Predictions.Commands;
using SmartBakery.Domain.Entities;
using SmartBakery.Domain.Enums;

namespace SmartBakery.UnitTests.Predictions;

public class RequestPredictionCommandHandlerTests
{
    private readonly IRepository<Product> _productRepository = Substitute.For<IRepository<Product>>();
    private readonly IRepository<ModelVersion> _modelVersionRepository = Substitute.For<IRepository<ModelVersion>>();
    private readonly IRepository<Prediction> _predictionRepository = Substitute.For<IRepository<Prediction>>();
    private readonly IMachineLearningClient _mlClient = Substitute.For<IMachineLearningClient>();

    private RequestPredictionCommandHandler CreateHandler() =>
        new(_productRepository, _modelVersionRepository, _predictionRepository, _mlClient);

    private static MachineLearningModelInfo DefaultModelInfo() =>
        new("v1", "random_forest", DateTimeOffset.UtcNow, "2026-05-12T00:00:00", "val_mae");

    [Fact]
    public async Task Handle_ProductDoesNotExist_ThrowsNotFoundException()
    {
        var productId = Guid.NewGuid();
        _productRepository.FindAsync(productId, Arg.Any<CancellationToken>()).Returns((Product?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => CreateHandler().Handle(
            new RequestPredictionCommand(productId, new DateOnly(2026, 12, 15)),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_ValidRequest_PersistsPredictionWithModelVersion()
    {
        var product = Product.Create(Guid.NewGuid(), "Pastel de Chocolate", null, 350m);
        _productRepository.FindAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        _modelVersionRepository.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<ModelVersion, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<ModelVersion, object?>>[]>())
            .Returns([]);

        _mlClient.GetModelInfoAsync(Arg.Any<CancellationToken>()).Returns(DefaultModelInfo());
        _mlClient.PredictAsync(product.Id, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new MachineLearningPrediction(20.4m, "v1", "random_forest"));

        var result = await CreateHandler().Handle(
            new RequestPredictionCommand(product.Id, new DateOnly(2026, 12, 15)),
            TestContext.Current.CancellationToken);

        Assert.Equal(20.4m, result.PredictedQuantity);
        Assert.Equal("Pastel de Chocolate", result.ProductName);
        Assert.Equal("v1", result.ModelVersion);

        // El modelo nuevo se registra y se promueve a Production.
        _modelVersionRepository.Received(1).Add(Arg.Is<ModelVersion>(m => m.Version == "v1" && m.IsProduction));
        _predictionRepository.Received(1).Add(Arg.Is<Prediction>(p => p.PredictedQuantity == 20.4m && p.ProductId == product.Id));
        await _predictionRepository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NewModelVersion_RetiresPreviousProductionModel()
    {
        var product = Product.Create(Guid.NewGuid(), "Pastel de Chocolate", null, 350m);
        _productRepository.FindAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var oldModel = ModelVersion.Create("v0", "linear_regression", "sales", "models/model_v0.joblib", DateTime.UtcNow.AddDays(-10));
        oldModel.Promote();

        _modelVersionRepository.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<ModelVersion, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<ModelVersion, object?>>[]>())
            .Returns(call =>
            {
                var predicate = call.ArgAt<System.Linq.Expressions.Expression<Func<ModelVersion, bool>>>(0).Compile();
                return (IReadOnlyList<ModelVersion>)new[] { oldModel }.Where(predicate).ToList();
            });

        _mlClient.GetModelInfoAsync(Arg.Any<CancellationToken>()).Returns(DefaultModelInfo());
        _mlClient.PredictAsync(product.Id, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new MachineLearningPrediction(18.0m, "v1", "random_forest"));

        await CreateHandler().Handle(
            new RequestPredictionCommand(product.Id, new DateOnly(2026, 12, 15)),
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelStatus.Retired, oldModel.Status);
    }
}
