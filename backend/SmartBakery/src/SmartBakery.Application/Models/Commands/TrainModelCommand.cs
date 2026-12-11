using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;
using System.Text.Json;

namespace SmartBakery.Application.Models.Commands;

/// <summary>
/// Entrena en el ML Service y registra el resultado como CANDIDATO en
/// PostgreSQL con sus métricas. No cambia el modelo en producción.
/// Además guarda un Experiment (dataset, features, hiperparámetros, métricas).
/// </summary>
public sealed record TrainModelCommand : IRequest<ModelVersionDto>;

public sealed class TrainModelCommandHandler(
    IMachineLearningClient mlClient,
    IRepository<ModelVersion> modelRepository,
    IRepository<Experiment> experimentRepository)
    : IRequestHandler<TrainModelCommand, ModelVersionDto>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ModelVersionDto> Handle(TrainModelCommand request, CancellationToken cancellationToken)
    {
        var result = await mlClient.TrainAsync(cancellationToken);

        if (!result.Metrics.TryGetValue(result.Algorithm, out var splits))
            throw new MachineLearningException($"ML Service did not return metrics for '{result.Algorithm}'.");

        var bestTest = splits.Test;
        var candidate = ModelVersion.Create(
            result.Version,
            result.Algorithm,
            datasetVersion: result.DatasetVersion,
            modelPath: $"models/candidates/model_{result.Version}.joblib",
            trainingDate: DateTime.UtcNow,
            mae: bestTest.Mae,
            rmse: bestTest.Rmse,
            r2: bestTest.R2);

        // Tracking del experimento (MLOps): dataset, features, hiperparámetros
        // y comparación completa de modelos en columnas JSONB.
        var experiment = Experiment.Create(
            name: $"train-{result.Version}-{DateTime.UtcNow:yyyyMMddHHmmss}",
            datasetVersion: result.DatasetVersion,
            rows: result.Rows,
            bestAlgorithm: result.Algorithm,
            featuresJson: JsonSerializer.Serialize(result.Features, JsonOptions),
            hyperparametersJson: JsonSerializer.Serialize(result.Hyperparameters, JsonOptions),
            metricsJson: JsonSerializer.Serialize(result.Metrics, JsonOptions));

        modelRepository.Add(candidate);
        experimentRepository.Add(experiment);
        await modelRepository.SaveChangesAsync(cancellationToken);

        return ModelVersionDto.FromEntity(candidate);
    }
}
