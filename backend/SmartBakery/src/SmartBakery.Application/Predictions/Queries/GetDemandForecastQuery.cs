using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Predictions.Commands;

namespace SmartBakery.Application.Predictions.Queries;

/// <summary>
/// Pronóstico de producción a 7 o 30 días (no persiste predicciones:
/// es una consulta de planificación bajo demanda).
/// </summary>
public sealed record GetDemandForecastQuery(int Days = 7, IReadOnlyList<Guid>? ProductIds = null)
    : IRequest<DemandForecastResult>;

public sealed class GetDemandForecastQueryValidator : AbstractValidator<GetDemandForecastQuery>
{
    public GetDemandForecastQueryValidator() =>
        RuleFor(q => q.Days).InclusiveBetween(1, 30);
}

public sealed class GetDemandForecastQueryHandler(IMachineLearningClient mlClient)
    : IRequestHandler<GetDemandForecastQuery, DemandForecastResult>
{
    public Task<DemandForecastResult> Handle(GetDemandForecastQuery request, CancellationToken cancellationToken) =>
        mlClient.ForecastAsync(request.Days, request.ProductIds, cancellationToken);
}
