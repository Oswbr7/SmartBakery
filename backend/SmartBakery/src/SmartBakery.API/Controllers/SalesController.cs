using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartBakery.Application.Common.Pagination;
using SmartBakery.Application.Sales;
using SmartBakery.Application.Sales.Commands;
using SmartBakery.Application.Sales.Queries;

namespace SmartBakery.API.Controllers;

/// <summary>Body del POST /api/v1/sales. El UserId NO viene del cliente:
/// se toma del token JWT del usuario autenticado.</summary>
public sealed record CreateSaleRequest(
    DateTime SaleDate,
    IReadOnlyList<CreateSaleItemRequest> Items,
    decimal DiscountAmount = 0,
    Guid? PromotionId = null);

[ApiController]
[Authorize]
[Route("api/v1/[controller]")]
public sealed class SalesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<SaleSummaryDto>>> GetSales(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetSalesQuery(page, pageSize, from, to), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SaleDto>> GetSaleById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetSaleByIdQuery(id), cancellationToken);
        return Ok(result);
    }

    // La venta queda a nombre del usuario autenticado (claim "sub" del JWT).
    [HttpPost]
    public async Task<ActionResult<SaleDto>> CreateSale(CreateSaleRequest request, CancellationToken cancellationToken)
    {
        var command = new CreateSaleCommand(User.GetUserId(), request.SaleDate, request.Items, request.DiscountAmount, request.PromotionId);
        var result = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetSaleById), new { id = result.Id }, result);
    }
}
