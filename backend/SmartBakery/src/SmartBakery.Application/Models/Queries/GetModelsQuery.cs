using MediatR;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Models.Queries;

/// <summary>Lista el historial de versiones de modelos con sus métricas y estados.</summary>
public sealed record GetModelsQuery : IRequest<IReadOnlyList<ModelVersionDto>>;

public sealed class GetModelsQueryHandler(IRepository<ModelVersion> modelRepository)
    : IRequestHandler<GetModelsQuery, IReadOnlyList<ModelVersionDto>>
{
    public async Task<IReadOnlyList<ModelVersionDto>> Handle(GetModelsQuery request, CancellationToken cancellationToken)
    {
        var models = await modelRepository.ListAsync(predicate: null, cancellationToken);
        return [.. models.OrderByDescending(m => m.TrainingDate).Select(ModelVersionDto.FromEntity)];
    }
}
