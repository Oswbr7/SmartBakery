using MediatR;
using SmartBakery.Application.Common.Interfaces;

namespace SmartBakery.Application.Models.Queries;

/// <summary>Obtiene las métricas del último entrenamiento en el ML Service.</summary>
public sealed record GetModelMetricsQuery : IRequest<MachineLearningMetrics>;

public sealed class GetModelMetricsQueryHandler(IMachineLearningClient mlClient)
    : IRequestHandler<GetModelMetricsQuery, MachineLearningMetrics>
{
    public Task<MachineLearningMetrics> Handle(GetModelMetricsQuery request, CancellationToken cancellationToken) =>
        mlClient.GetMetricsAsync(cancellationToken);
}
