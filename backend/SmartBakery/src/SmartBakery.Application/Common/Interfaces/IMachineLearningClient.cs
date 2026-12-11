namespace SmartBakery.Application.Common.Interfaces;

/// <summary>
/// Cliente tipado hacia el ML Service (Python/FastAPI). La implementación
/// (HttpClient, timeout, headers, serialización) vive en Infrastructure.
/// </summary>
public interface IMachineLearningClient
{
    Task<MachineLearningPrediction> PredictAsync(Guid productId, DateOnly date, CancellationToken cancellationToken = default);

    Task<MachineLearningModelInfo> GetModelInfoAsync(CancellationToken cancellationToken = default);

    Task<MachineLearningMetrics> GetMetricsAsync(CancellationToken cancellationToken = default);

    Task<MachineLearningTrainingResult> TrainAsync(CancellationToken cancellationToken = default);

    Task<MachineLearningModelInfo> PromoteModelAsync(string version, CancellationToken cancellationToken = default);

    Task RejectModelAsync(string version, CancellationToken cancellationToken = default);
}

public sealed record MachineLearningPrediction(decimal Prediction, string ModelVersion, string Algorithm);

public sealed record MachineLearningModelInfo(
    string Version,
    string Algorithm,
    DateTimeOffset TrainedAt,
    string TrainEndDate,
    string BestBy);

public sealed record MachineLearningMetrics(
    string Version,
    string BestModel,
    IReadOnlyDictionary<string, ModelSplitMetrics> Metrics);

public sealed record ModelSplitMetrics(ModelMetricValues Val, ModelMetricValues Test);

public sealed record ModelMetricValues(double Mae, double Rmse, double R2);

public sealed record MachineLearningTrainingResult(
    string Version,
    string Algorithm,
    int Rows,
    IReadOnlyDictionary<string, ModelSplitMetrics> Metrics,
    string DatasetVersion,
    IReadOnlyList<string> Features,
    IReadOnlyDictionary<string, Dictionary<string, object>> Hyperparameters);
