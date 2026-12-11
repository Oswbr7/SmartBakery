using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Common;
using SmartBakery.Domain.Entities;
using SmartBakery.Domain.Enums;

namespace SmartBakery.Application.Models.Commands;

/// <summary>
/// Promueve un candidato a Production si cumple la regla de MLOps:
/// New MAE &lt; Production MAE. Activa el modelo en Python y actualiza la BD.
/// </summary>
public sealed record PromoteModelCommand(Guid Id) : IRequest<ModelVersionDto>;

public sealed class PromoteModelCommandHandler(
    IRepository<ModelVersion> modelRepository,
    IMachineLearningClient mlClient)
    : IRequestHandler<PromoteModelCommand, ModelVersionDto>
{
    public async Task<ModelVersionDto> Handle(PromoteModelCommand request, CancellationToken cancellationToken)
    {
        var candidate = await modelRepository.FindAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(ModelVersion), request.Id);

        if (candidate.Status == ModelStatus.Production)
            return ModelVersionDto.FromEntity(candidate);

        if (candidate.Status != ModelStatus.Candidate)
            throw new DomainException($"Only a Candidate can be promoted (current status: {candidate.Status}).");

        var productionModels = await modelRepository.ListAsync(m => m.Status == ModelStatus.Production, cancellationToken);
        var current = productionModels.FirstOrDefault();

        if (current is not null && (candidate.Mae is null || current.Mae is null || candidate.Mae >= current.Mae))
        {
            throw new DomainException(
                $"Cannot promote {candidate.Version}: MAE ({candidate.Mae}) must be lower than the current production MAE ({current.Mae}).");
        }

        // Primero se activa el archivo en el ML Service; si falla, la BD
        // no queda inconsistente.
        await mlClient.PromoteModelAsync(candidate.Version, cancellationToken);

        foreach (var model in productionModels)
        {
            model.Retire();
            modelRepository.Update(model);
        }

        candidate.Promote();
        modelRepository.Update(candidate);
        await modelRepository.SaveChangesAsync(cancellationToken);

        return ModelVersionDto.FromEntity(candidate);
    }
}
