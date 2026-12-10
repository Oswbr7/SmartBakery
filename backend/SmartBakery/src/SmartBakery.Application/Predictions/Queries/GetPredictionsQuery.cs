using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Common.Pagination;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Predictions.Queries;

public sealed record GetPredictionsQuery(
    int Page = 1,
    int PageSize = 20,
    Guid? ProductId = null,
    DateOnly? From = null,
    DateOnly? To = null)
    : IRequest<PagedResult<PredictionDto>>;

public sealed class GetPredictionsQueryHandler(
    IRepository<Prediction> predictionRepository,
    IRepository<ModelVersion> modelVersionRepository)
    : IRequestHandler<GetPredictionsQuery, PagedResult<PredictionDto>>
{
    public async Task<PagedResult<PredictionDto>> Handle(GetPredictionsQuery request, CancellationToken cancellationToken)
    {
        var (items, totalCount) = await predictionRepository.PageAsync(
            predicate: p =>
                (request.ProductId == null || p.ProductId == request.ProductId) &&
                (request.From == null || p.PredictionDate >= request.From) &&
                (request.To == null || p.PredictionDate <= request.To),
            orderBy: p => p.CreatedAt,
            page: request.Page,
            pageSize: request.PageSize,
            cancellationToken,
            descending: true,
            includes: p => p.Product!);

        var modelVersions = await modelVersionRepository.ListAsync(predicate: null, cancellationToken);
        var versionById = modelVersions.ToDictionary(m => m.Id, m => m.Version);

        return new PagedResult<PredictionDto>(
            [.. items.Select(p => PredictionDto.FromEntity(p, p.Product!.Name, versionById.GetValueOrDefault(p.ModelVersionId, "unknown")))],
            request.Page,
            request.PageSize,
            totalCount);
    }
}

public sealed record GetPredictionByIdQuery(Guid Id) : IRequest<PredictionDto>;

public sealed class GetPredictionByIdQueryHandler(
    IRepository<Prediction> predictionRepository,
    IRepository<ModelVersion> modelVersionRepository)
    : IRequestHandler<GetPredictionByIdQuery, PredictionDto>
{
    public async Task<PredictionDto> Handle(GetPredictionByIdQuery request, CancellationToken cancellationToken)
    {
        var prediction = await predictionRepository.FindAsync(request.Id, cancellationToken, p => p.Product!)
            ?? throw new NotFoundException(nameof(Prediction), request.Id);

        var model = await modelVersionRepository.FindAsync(prediction.ModelVersionId, cancellationToken)
            ?? throw new NotFoundException(nameof(ModelVersion), prediction.ModelVersionId);

        return PredictionDto.FromEntity(prediction, prediction.Product!.Name, model.Version);
    }
}
