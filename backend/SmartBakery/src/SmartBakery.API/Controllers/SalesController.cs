using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartBakery.Application.Common.Pagination;
using SmartBakery.Application.Sales;
using SmartBakery.Application.Sales.Commands;
using SmartBakery.Application.Sales.Queries;

namespace SmartBakery.API.Controllers;

[ApiController]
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

    // TODO(Fase 2): el UserId vendrá del token JWT del usuario autenticado,
    // no del body. Mientras no exista autenticación se recibe en el request.
    [HttpPost]
    public async Task<ActionResult<SaleDto>> CreateSale(CreateSaleCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetSaleById), new { id = result.Id }, result);
    }
}
