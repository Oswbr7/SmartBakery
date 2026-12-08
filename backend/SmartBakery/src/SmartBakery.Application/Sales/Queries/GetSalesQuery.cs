using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Common.Pagination;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Sales.Queries;

/// <summary>
/// Historial de ventas con filtros opcionales por rango de fechas y paginación.
/// from/to deben ser UTC (misma regla que las fechas del dominio).
/// </summary>
public sealed record GetSalesQuery(
    int Page = 1,
    int PageSize = 20,
    DateTime? From = null,
    DateTime? To = null)
    : IRequest<PagedResult<SaleSummaryDto>>;

public sealed class GetSalesQueryValidator : AbstractValidator<GetSalesQuery>
{
    public GetSalesQueryValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);
        RuleFor(q => q.From).MustBeUtcWhenPresent();
        RuleFor(q => q.To).MustBeUtcWhenPresent();
        RuleFor(q => q).Must(q => q.From is null || q.To is null || q.From <= q.To)
            .WithMessage("From must be earlier than or equal to To.");
    }
}

file static class UtcValidationExtensions
{
    public static IRuleBuilderOptions<T, DateTime?> MustBeUtcWhenPresent<T>(this IRuleBuilder<T, DateTime?> rule) =>
        rule.Must(value => value is null || value.Value.Kind == DateTimeKind.Utc)
            .WithMessage("{PropertyName} must be expressed in UTC.");
}

public sealed class GetSalesQueryHandler(IRepository<Sale> saleRepository)
    : IRequestHandler<GetSalesQuery, PagedResult<SaleSummaryDto>>
{
    public async Task<PagedResult<SaleSummaryDto>> Handle(GetSalesQuery request, CancellationToken cancellationToken)
    {
        var (items, totalCount) = await saleRepository.PageAsync(
            predicate: s =>
                (request.From == null || s.SaleDate >= request.From) &&
                (request.To == null || s.SaleDate <= request.To),
            orderBy: s => s.SaleDate,
            page: request.Page,
            pageSize: request.PageSize,
            cancellationToken,
            includes: s => s.Items);

        return new PagedResult<SaleSummaryDto>(
            [.. items.Select(SaleSummaryDto.FromEntity)],
            request.Page,
            request.PageSize,
            totalCount);
    }
}
