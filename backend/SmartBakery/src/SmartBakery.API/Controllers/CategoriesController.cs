using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartBakery.Application.Categories;
using SmartBakery.Application.Categories.Commands;
using SmartBakery.Application.Categories.Queries;

namespace SmartBakery.API.Controllers;

/// <summary>
/// Catálogo de categorías. Lectura para cualquier usuario autenticado;
/// escritura solo Admin (Docs/Architecture.md §26).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/[controller]")]
public sealed class CategoriesController(ISender sender) : ControllerBase
{
    public sealed record SetStatusRequest(bool IsActive);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> GetCategories(
        [FromQuery] bool? isActive = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetCategoriesQuery(isActive), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CategoryDto>> GetCategoryById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCategoryByIdQuery(id), cancellationToken);
        return Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<CategoryDto>> CreateCategory(CreateCategoryCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetCategoryById), new { id = result.Id }, result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CategoryDto>> UpdateCategory(Guid id, UpdateCategoryRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdateCategoryCommand(id, request.Name, request.Description), cancellationToken);
        return Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<CategoryDto>> SetCategoryStatus(Guid id, SetStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetCategoryStatusCommand(id, request.IsActive), cancellationToken);
        return Ok(result);
    }

    public sealed record UpdateCategoryRequest(string Name, string? Description);
}
