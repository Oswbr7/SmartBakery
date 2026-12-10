using MediatR;
using SmartBakery.Application.Common.Interfaces;

namespace SmartBakery.Application.Models.Commands;

/// <summary>
/// Solicita al ML Service re-entrenar el modelo. Solo Admin puede ejecutarlo.
/// El versionado/promoción de candidatos se completa en la Fase 11.
/// </summary>
public sealed record TrainModelCommand : IRequest<MachineLearningTrainingResult>;

public sealed class TrainModelCommandHandler(IMachineLearningClient mlClient)
    : IRequestHandler<TrainModelCommand, MachineLearningTrainingResult>
{
    public Task<MachineLearningTrainingResult> Handle(TrainModelCommand request, CancellationToken cancellationToken) =>
        mlClient.TrainAsync(cancellationToken);
}
