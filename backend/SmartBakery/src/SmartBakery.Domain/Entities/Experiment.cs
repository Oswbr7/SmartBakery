using SmartBakery.Domain.Common;

namespace SmartBakery.Domain.Entities;

/// <summary>
/// Registro de un experimento de entrenamiento (Roadmap Fase 12).
/// Guarda qué dataset se usó, qué features/hiperparámetros se probaron y
/// las métricas de todos los modelos comparados (JSONB).
/// </summary>
public sealed class Experiment : Entity, IHasCreatedAt
{
    public const int NameMaxLength = 100;
    public const int DatasetVersionMaxLength = 100;
    public const int AlgorithmMaxLength = 100;

    public string Name { get; private set; } = string.Empty;
    public string DatasetVersion { get; private set; } = string.Empty;
    public int Rows { get; private set; }
    public string BestAlgorithm { get; private set; } = string.Empty;
    public string FeaturesJson { get; private set; } = "[]";
    public string HyperparametersJson { get; private set; } = "{}";
    public string MetricsJson { get; private set; } = "{}";
    public DateTime CreatedAt { get; private set; }

    private Experiment() { }

    public static Experiment Create(
        string name,
        string datasetVersion,
        int rows,
        string bestAlgorithm,
        string featuresJson,
        string hyperparametersJson,
        string metricsJson)
    {
        return new Experiment
        {
            Name = Guard.AgainstNullOrWhiteSpace(name, nameof(Name), NameMaxLength),
            DatasetVersion = Guard.AgainstNullOrWhiteSpace(datasetVersion, nameof(DatasetVersion), DatasetVersionMaxLength),
            Rows = Guard.AgainstNegativeOrZero(rows, nameof(Rows)),
            BestAlgorithm = Guard.AgainstNullOrWhiteSpace(bestAlgorithm, nameof(BestAlgorithm), AlgorithmMaxLength),
            FeaturesJson = string.IsNullOrWhiteSpace(featuresJson) ? "[]" : featuresJson,
            HyperparametersJson = string.IsNullOrWhiteSpace(hyperparametersJson) ? "{}" : hyperparametersJson,
            MetricsJson = string.IsNullOrWhiteSpace(metricsJson) ? "{}" : metricsJson
        };
    }
}
