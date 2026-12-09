using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartBakery.Application.Dashboard;
using SmartBakery.Application.Dashboard.Queries;

namespace SmartBakery.API.Controllers;

/// <summary>
/// KPIs y agregaciones para el dashboard. Lectura para cualquier usuario
/// autenticado; todos los cálculos se hacen en el backend.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/[controller]")]
public sealed class DashboardController(ISender sender) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetDashboardSummaryQuery(), cancellationToken);
        return Ok(result);
    }

    [HttpGet("sales-over-time")]
    public async Task<ActionResult<IReadOnlyList<SalesOverTimePointDto>>> GetSalesOverTime(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetSalesOverTimeQuery(from, to), cancellationToken);
        return Ok(result);
    }

    [HttpGet("top-products")]
    public async Task<ActionResult<IReadOnlyList<TopProductDto>>> GetTopProducts(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetTopProductsQuery(from, to, limit), cancellationToken);
        return Ok(result);
    }

    [HttpGet("sales-by-category")]
    public async Task<ActionResult<IReadOnlyList<SalesByCategoryDto>>> GetSalesByCategory(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetSalesByCategoryQuery(from, to), cancellationToken);
        return Ok(result);
    }
}
