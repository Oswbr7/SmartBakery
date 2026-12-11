using System.Text.Json;
using MediatR;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Common.Pagination;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Models.Queries;

public sealed record ExperimentDto(
    Guid Id,
    string Name,
    string DatasetVersion,
    int Rows,
    string BestAlgorithm,
    IReadOnlyList<string> Features,
    JsonElement Hyperparameters,
    JsonElement Metrics,
    DateTime CreatedAt);

/// <summary>Historial de experimentos de entrenamiento, más recientes primero.</summary>
public sealed record GetExperimentsQuery(int Page = 1, int PageSize = 20)
    : IRequest<PagedResult<ExperimentDto>>;

public sealed class GetExperimentsQueryHandler(IRepository<Experiment> experimentRepository)
    : IRequestHandler<GetExperimentsQuery, PagedResult<ExperimentDto>>
{
    public async Task<PagedResult<ExperimentDto>> Handle(GetExperimentsQuery request, CancellationToken cancellationToken)
    {
        var (items, totalCount) = await experimentRepository.PageAsync(
            predicate: null,
            orderBy: e => e.CreatedAt,
            page: request.Page,
            pageSize: request.PageSize,
            cancellationToken,
            descending: true);

        return new PagedResult<ExperimentDto>(
            [.. items.Select(Map)],
            request.Page,
            request.PageSize,
            totalCount);
    }

    private static ExperimentDto Map(Experiment experiment) => new(
        experiment.Id,
        experiment.Name,
        experiment.DatasetVersion,
        experiment.Rows,
        experiment.BestAlgorithm,
        JsonSerializer.Deserialize<List<string>>(experiment.FeaturesJson) ?? [],
        JsonDocument.Parse(experiment.HyperparametersJson).RootElement.Clone(),
        JsonDocument.Parse(experiment.MetricsJson).RootElement.Clone(),
        experiment.CreatedAt);
}
