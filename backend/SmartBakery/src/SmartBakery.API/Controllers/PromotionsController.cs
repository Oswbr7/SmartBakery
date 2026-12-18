using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartBakery.Application.Promotions;

namespace SmartBakery.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/[controller]")]
public sealed class PromotionsController(ISender sender) : ControllerBase
{
    public sealed record SetStatusRequest(bool IsActive);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PromotionDto>>> GetPromotions(
        [FromQuery] bool? isActive = null,
        [FromQuery] DateOnly? date = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetPromotionsQuery(isActive, date), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PromotionDto>> GetPromotionById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPromotionByIdQuery(id), cancellationToken);
        return Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<PromotionDto>> CreatePromotion(CreatePromotionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetPromotionById), new { id = result.Id }, result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PromotionDto>> UpdatePromotion(Guid id, UpdatePromotionCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id) return BadRequest();
        var result = await sender.Send(command, cancellationToken);
        return Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<PromotionDto>> SetStatus(Guid id, SetStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetPromotionStatusCommand(id, request.IsActive), cancellationToken);
        return Ok(result);
    }
}
