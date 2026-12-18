using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartBakery.Application.Common.Pagination;
using SmartBakery.Application.Products;
using SmartBakery.Application.Products.Commands;
using SmartBakery.Application.Products.Queries;

namespace SmartBakery.API.Controllers;

/// <summary>
/// Endpoints de productos. El controller solo traduce HTTP ↔ MediatR:
/// toda la lógica vive en los handlers de Application.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/[controller]")]
public sealed class ProductsController(ISender sender) : ControllerBase
{
    public sealed record UpdateProductRequest(Guid CategoryId, string Name, string? Description, decimal Price);
    public sealed record SetStatusRequest(bool IsActive);
    public sealed record ReceiveStockRequest(int Quantity);

    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductDto>>> GetProducts(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] Guid? categoryId = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetProductsQuery(page, pageSize, categoryId, isActive, search), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProductDto>> GetProductById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetProductByIdQuery(id), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}/price-history")]
    public async Task<ActionResult<IReadOnlyList<ProductPriceHistoryDto>>> GetPriceHistory(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetProductPriceHistoryQuery(id), cancellationToken);
        return Ok(result);
    }

    // Solo Admin puede crear productos (Docs/Architecture.md §26).
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ProductDto>> CreateProduct(CreateProductCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetProductById), new { id = result.Id }, result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ProductDto>> UpdateProduct(Guid id, UpdateProductRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdateProductCommand(id, request.CategoryId, request.Name, request.Description, request.Price);
        var result = await sender.Send(command, cancellationToken);
        return Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<ProductDto>> SetProductStatus(Guid id, SetStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetProductStatusCommand(id, request.IsActive), cancellationToken);
        return Ok(result);
    }

    // Registrar producción terminada (+N unidades al stock).
    [Authorize(Roles = "Admin")]
    [HttpPost("{id:guid}/stock")]
    public async Task<ActionResult<ProductDto>> ReceiveStock(Guid id, ReceiveStockRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReceiveProductStockCommand(id, request.Quantity), cancellationToken);
        return Ok(result);
    }
}
