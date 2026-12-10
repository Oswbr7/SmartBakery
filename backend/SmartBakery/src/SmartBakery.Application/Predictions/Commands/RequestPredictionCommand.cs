using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;
using SmartBakery.Domain.Enums;

namespace SmartBakery.Application.Predictions.Commands;

/// <summary>
/// Flujo de una predicción (Docs/Api.md §36):
/// valida producto → consulta el modelo activo en Python → registra el
/// ModelVersion en PostgreSQL (si es nuevo) → predice → persiste Prediction.
/// </summary>
public sealed record RequestPredictionCommand(Guid ProductId, DateOnly Date) : IRequest<PredictionDto>;

public sealed class RequestPredictionCommandValidator : AbstractValidator<RequestPredictionCommand>
{
    public RequestPredictionCommandValidator()
    {
        RuleFor(c => c.ProductId).NotEmpty();
        RuleFor(c => c.Date).NotEmpty();
    }
}

public sealed class RequestPredictionCommandHandler(
    IRepository<Product> productRepository,
    IRepository<ModelVersion> modelVersionRepository,
    IRepository<Prediction> predictionRepository,
    IMachineLearningClient mlClient)
    : IRequestHandler<RequestPredictionCommand, PredictionDto>
{
    public async Task<PredictionDto> Handle(RequestPredictionCommand request, CancellationToken cancellationToken)
    {
        var product = await productRepository.FindAsync(request.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), request.ProductId);

        var modelInfo = await mlClient.GetModelInfoAsync(cancellationToken);
        var modelVersion = await EnsureModelVersionAsync(modelInfo, cancellationToken);

        var result = await mlClient.PredictAsync(request.ProductId, request.Date, cancellationToken);

        var prediction = Prediction.Create(product.Id, request.Date, result.Prediction, modelVersion.Id);
        predictionRepository.Add(prediction);
        await predictionRepository.SaveChangesAsync(cancellationToken);

        return PredictionDto.FromEntity(prediction, product.Name, modelVersion.Version);
    }

    /// <summary>
    /// Registra el modelo en PostgreSQL si es la primera vez que se usa y lo
    /// promueve a Production (retirando el modelo de producción anterior).
    /// </summary>
    private async Task<ModelVersion> EnsureModelVersionAsync(MachineLearningModelInfo info, CancellationToken cancellationToken)
    {
        var existing = (await modelVersionRepository.ListAsync(
            m => m.Version == info.Version && m.Algorithm == info.Algorithm,
            cancellationToken)).FirstOrDefault();

        if (existing is not null)
            return existing;

        await RetireCurrentProductionAsync(cancellationToken);

        var version = ModelVersion.Create(
            info.Version,
            info.Algorithm,
            datasetVersion: "sales_history",
            modelPath: $"models/production/model_{info.Version}.joblib",
            trainingDate: info.TrainedAt.UtcDateTime);

        version.Promote();
        modelVersionRepository.Add(version);
        await modelVersionRepository.SaveChangesAsync(cancellationToken);

        return version;
    }

    private async Task RetireCurrentProductionAsync(CancellationToken cancellationToken)
    {
        var current = await modelVersionRepository.ListAsync(m => m.Status == ModelStatus.Production, cancellationToken);
        foreach (var model in current)
        {
            model.Retire();
            modelVersionRepository.Update(model);
        }
    }
}
