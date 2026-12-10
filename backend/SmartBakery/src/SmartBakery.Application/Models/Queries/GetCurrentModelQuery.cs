using MediatR;
using SmartBakery.Application.Common.Interfaces;

namespace SmartBakery.Application.Models.Queries;

/// <summary>Obtiene la información del modelo activo en el ML Service.</summary>
public sealed record GetCurrentModelQuery : IRequest<MachineLearningModelInfo>;

public sealed class GetCurrentModelQueryHandler(IMachineLearningClient mlClient)
    : IRequestHandler<GetCurrentModelQuery, MachineLearningModelInfo>
{
    public Task<MachineLearningModelInfo> Handle(GetCurrentModelQuery request, CancellationToken cancellationToken) =>
        mlClient.GetModelInfoAsync(cancellationToken);
}
