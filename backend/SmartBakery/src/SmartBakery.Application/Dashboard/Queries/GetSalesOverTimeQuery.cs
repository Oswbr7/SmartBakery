using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Dashboard.Queries;

public sealed record GetSalesOverTimeQuery(DateTime? From = null, DateTime? To = null)
    : IRequest<IReadOnlyList<SalesOverTimePointDto>>;

public sealed class GetSalesOverTimeQueryValidator : AbstractValidator<GetSalesOverTimeQuery>
{
    public GetSalesOverTimeQueryValidator()
    {
        RuleFor(q => q.From).Must(value => value is null || value.Value.Kind == DateTimeKind.Utc)
            .WithMessage("{PropertyName} must be expressed in UTC.");
        RuleFor(q => q.To).Must(value => value is null || value.Value.Kind == DateTimeKind.Utc)
            .WithMessage("{PropertyName} must be expressed in UTC.");
        RuleFor(q => q).Must(q => q.From is null || q.To is null || q.From <= q.To)
            .WithMessage("From must be earlier than or equal to To.");
    }
}

/// <summary>
/// Ventas agrupadas por día. Por defecto devuelve los últimos 30 días.
/// La agrupación se hace por fecha UTC (las fechas de venta se guardan en UTC).
/// </summary>
public sealed class GetSalesOverTimeQueryHandler(IRepository<Sale> saleRepository)
    : IRequestHandler<GetSalesOverTimeQuery, IReadOnlyList<SalesOverTimePointDto>>
{
    public async Task<IReadOnlyList<SalesOverTimePointDto>> Handle(GetSalesOverTimeQuery request, CancellationToken cancellationToken)
    {
        var to = request.To ?? DateTime.UtcNow;
        var from = request.From ?? to.AddDays(-29).Date;

        var sales = await saleRepository.ListAsync(
            s => s.SaleDate >= from && s.SaleDate <= to,
            cancellationToken,
            s => s.Items);

        return [.. sales
            .GroupBy(s => DateOnly.FromDateTime(s.SaleDate))
            .Select(g => new SalesOverTimePointDto(
                Date: g.Key,
                Quantity: g.SelectMany(s => s.Items).Sum(i => i.Quantity),
                Revenue: g.Sum(s => s.TotalAmount)))
            .OrderBy(p => p.Date)];
    }
}
