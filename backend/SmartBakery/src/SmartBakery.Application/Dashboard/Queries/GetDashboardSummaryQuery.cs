using MediatR;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Dashboard.Queries;

public sealed record GetDashboardSummaryQuery : IRequest<DashboardSummaryDto>;

public sealed class GetDashboardSummaryQueryHandler(
    IRepository<Sale> saleRepository,
    IRepository<Product> productRepository)
    : IRequestHandler<GetDashboardSummaryQuery, DashboardSummaryDto>
{
    public async Task<DashboardSummaryDto> Handle(GetDashboardSummaryQuery request, CancellationToken cancellationToken)
    {
        // Todas las fechas del dashboard trabajan en UTC (regla del dominio).
        var now = DateTime.UtcNow;
        var todayStart = now.Date;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        // KPIs de "hoy" y "este mes" son conteos y sumas: los items no hacen falta.
        var todaySales = await saleRepository.ListAsync(s => s.SaleDate >= todayStart, cancellationToken);
        var monthSales = await saleRepository.ListAsync(s => s.SaleDate >= monthStart, cancellationToken);
        var activeProducts = await productRepository.CountAsync(p => p.IsActive, cancellationToken);

        return new DashboardSummaryDto(
            SalesToday: todaySales.Count,
            RevenueToday: todaySales.Sum(s => s.TotalAmount),
            SalesThisMonth: monthSales.Count,
            RevenueThisMonth: monthSales.Sum(s => s.TotalAmount),
            ActiveProducts: activeProducts);
    }
}
