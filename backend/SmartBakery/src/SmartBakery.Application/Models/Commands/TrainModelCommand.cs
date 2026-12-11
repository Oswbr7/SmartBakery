using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;
using SmartBakery.Domain.Enums;

namespace SmartBakery.Application.Models.Commands;

/// <summary>
/// Entrena en el ML Service y registra el resultado como CANDIDATO en
/// PostgreSQL con sus métricas. No cambia el modelo en producción.
/// </summary>
public sealed record TrainModelCommand : IRequest<ModelVersionDto>;

public sealed class TrainModelCommandHandler(IMachineLearningClient mlClient, IRepository<ModelVersion> modelRepository)
    : IRequestHandler<TrainModelCommand, ModelVersionDto>
{
    public async Task<ModelVersionDto> Handle(TrainModelCommand request, CancellationToken cancellationToken)
    {
        var result = await mlClient.TrainAsync(cancellationToken);

        if (!result.Metrics.TryGetValue(result.Algorithm, out var splits))
            throw new MachineLearningException($"ML Service did not return metrics for '{result.Algorithm}'.");

        var bestTest = splits.Test;
        var candidate = ModelVersion.Create(
            result.Version,
            result.Algorithm,
            datasetVersion: "sales_history",
            modelPath: $"models/candidates/model_{result.Version}.joblib",
            trainingDate: DateTime.UtcNow,
            mae: bestTest.Mae,
            rmse: bestTest.Rmse,
            r2: bestTest.R2);

        modelRepository.Add(candidate);
        await modelRepository.SaveChangesAsync(cancellationToken);

        return ModelVersionDto.FromEntity(candidate);
    }
}
