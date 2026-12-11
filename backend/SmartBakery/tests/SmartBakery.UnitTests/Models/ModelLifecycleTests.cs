using NSubstitute;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Models.Commands;
using SmartBakery.Domain.Common;
using SmartBakery.Domain.Entities;
using SmartBakery.Domain.Enums;

namespace SmartBakery.UnitTests.Models;

public class ModelLifecycleTests
{
    private readonly IRepository<ModelVersion> _modelRepository = Substitute.For<IRepository<ModelVersion>>();
    private readonly IRepository<Experiment> _experimentRepository = Substitute.For<IRepository<Experiment>>();
    private readonly IMachineLearningClient _mlClient = Substitute.For<IMachineLearningClient>();

    private static MachineLearningTrainingResult TrainingResult(double mae) =>
        new("v2", "random_forest", 1000, new Dictionary<string, ModelSplitMetrics>
        {
            ["random_forest"] = new(new ModelMetricValues(mae - 0.1, 3.0, 0.65), new ModelMetricValues(mae, 3.2, 0.63)),
        },
        "sha256:abc123",
        ["day_of_week", "lag_1"],
        new Dictionary<string, Dictionary<string, object>> { ["random_forest"] = new() { ["n_estimators"] = 100 } });

    private void SetupProductionList(IReadOnlyList<ModelVersion> models) =>
        _modelRepository.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<ModelVersion, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<ModelVersion, object?>>[]>())
            .Returns(models);

    [Fact]
    public async Task Train_RegistersCandidateWithTestMetrics_WithoutTouchingProduction()
    {
        _mlClient.TrainAsync(Arg.Any<CancellationToken>()).Returns(TrainingResult(2.40));

        var result = await new TrainModelCommandHandler(_mlClient, _modelRepository, _experimentRepository)
            .Handle(new TrainModelCommand(), TestContext.Current.CancellationToken);

        Assert.Equal(ModelStatus.Candidate, result.Status);
        Assert.Equal(2.40, result.Mae);
        Assert.Equal(3.2, result.Rmse);
        Assert.Equal(0.63, result.R2);
        Assert.False(result.IsProduction());

        await _mlClient.DidNotReceive().PromoteModelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        _modelRepository.Received(1).Add(Arg.Any<ModelVersion>());
        _experimentRepository.Received(1).Add(Arg.Is<Experiment>(e =>
            e.DatasetVersion == "sha256:abc123" && e.Rows == 1000 && e.BestAlgorithm == "random_forest"));
    }

    [Fact]
    public async Task Promote_BetterMae_RetiresProductionAndPromotesCandidate()
    {
        var current = ModelVersion.Create("v1", "random_forest", "sales", "models/model_v1.joblib", DateTime.UtcNow.AddDays(-5));
        current.RecordMetrics(2.50, 3.3, 0.62);
        current.Promote();

        var candidate = ModelVersion.Create("v2", "random_forest", "sales", "models/model_v2.joblib", DateTime.UtcNow, 2.40, 3.1, 0.64);
        _modelRepository.FindAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);
        SetupProductionList([current]);
        _mlClient.PromoteModelAsync("v2", Arg.Any<CancellationToken>())
            .Returns(new MachineLearningModelInfo("v2", "random_forest", DateTimeOffset.UtcNow, "2026-12-01", "val_mae"));

        var result = await new PromoteModelCommandHandler(_modelRepository, _mlClient)
            .Handle(new PromoteModelCommand(candidate.Id), TestContext.Current.CancellationToken);

        Assert.Equal(ModelStatus.Production, result.Status);
        Assert.Equal(ModelStatus.Retired, current.Status);
        await _mlClient.Received(1).PromoteModelAsync("v2", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Promote_EqualOrWorseMae_IsRejectedByBusinessRule()
    {
        var current = ModelVersion.Create("v1", "random_forest", "sales", "models/model_v1.joblib", DateTime.UtcNow.AddDays(-5));
        current.RecordMetrics(2.40, 3.3, 0.62);
        current.Promote();

        var candidate = ModelVersion.Create("v2", "random_forest", "sales", "models/model_v2.joblib", DateTime.UtcNow, 2.40, 3.1, 0.64);
        _modelRepository.FindAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);
        SetupProductionList([current]);

        await Assert.ThrowsAsync<DomainException>(() => new PromoteModelCommandHandler(_modelRepository, _mlClient)
            .Handle(new PromoteModelCommand(candidate.Id), TestContext.Current.CancellationToken));

        Assert.Equal(ModelStatus.Candidate, candidate.Status);
        Assert.Equal(ModelStatus.Production, current.Status);
        await _mlClient.DidNotReceive().PromoteModelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Promote_WithoutProduction_PromotesDirectly()
    {
        var candidate = ModelVersion.Create("v1", "random_forest", "sales", "models/model_v1.joblib", DateTime.UtcNow, 2.40, 3.1, 0.64);
        _modelRepository.FindAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);
        SetupProductionList([]);
        _mlClient.PromoteModelAsync("v1", Arg.Any<CancellationToken>())
            .Returns(new MachineLearningModelInfo("v1", "random_forest", DateTimeOffset.UtcNow, "2026-12-01", "val_mae"));

        var result = await new PromoteModelCommandHandler(_modelRepository, _mlClient)
            .Handle(new PromoteModelCommand(candidate.Id), TestContext.Current.CancellationToken);

        Assert.Equal(ModelStatus.Production, result.Status);
    }

    [Fact]
    public async Task Reject_Candidate_MarksRejectedAndNotifiesMlService()
    {
        var candidate = ModelVersion.Create("v2", "random_forest", "sales", "models/model_v2.joblib", DateTime.UtcNow, 2.8, 3.5, 0.50);
        _modelRepository.FindAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);

        var result = await new RejectModelCommandHandler(_modelRepository, _mlClient)
            .Handle(new RejectModelCommand(candidate.Id), TestContext.Current.CancellationToken);

        Assert.Equal(ModelStatus.Rejected, result.Status);
        await _mlClient.Received(1).RejectModelAsync("v2", Arg.Any<CancellationToken>());
    }
}

internal static class ModelVersionAssertions
{
    public static bool IsProduction(this SmartBakery.Application.Models.ModelVersionDto dto) => dto.Status == ModelStatus.Production;
}
