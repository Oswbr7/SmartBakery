using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Common.Pagination;
using SmartBakery.Application.Predictions;
using SmartBakery.Application.Predictions.Commands;
using SmartBakery.Application.Predictions.Queries;

namespace SmartBakery.API.Controllers;

/// <summary>
/// Predicciones de demanda. Generar y consultar está permitido para cualquier
/// usuario autenticado (Admin y Employee, Docs/Architecture.md §26).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/[controller]")]
public sealed class PredictionsController(ISender sender) : ControllerBase
{
    public sealed record CreatePredictionRequest(Guid ProductId, DateOnly Date);
    public sealed record CreateBatchRequest(DateOnly Date, IReadOnlyList<Guid> ProductIds);

    [HttpGet]
    public async Task<ActionResult<PagedResult<PredictionDto>>> GetPredictions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] Guid? productId = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetPredictionsQuery(page, pageSize, productId, from, to), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PredictionDto>> GetPredictionById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPredictionByIdQuery(id), cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<PredictionDto>> CreatePrediction(CreatePredictionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RequestPredictionCommand(request.ProductId, request.Date), cancellationToken);
        return CreatedAtAction(nameof(GetPredictionById), new { id = result.Id }, result);
    }

    [HttpPost("batch")]
    public async Task<ActionResult<BatchPredictionsDto>> CreateBatch(CreateBatchRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RequestPredictionBatchCommand(request.Date, request.ProductIds), cancellationToken);
        return Ok(result);
    }

    /// <summary>Serie diaria de unidades reales vs predichas para los últimos N días.</summary>
    [HttpGet("comparison")]
    public async Task<ActionResult<IReadOnlyList<PredictionComparisonPointDto>>> GetComparison(
        [FromQuery] int days = 14,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetPredictionComparisonQuery(days), cancellationToken);
        return Ok(result);
    }

    /// <summary>Plan de producción: cruza el pronóstico con el stock para indicar cuánto hornear.</summary>
    [HttpGet("production-plan")]
    public async Task<ActionResult<ProductionPlanDto>> GetProductionPlan(
        [FromQuery] int days = 7,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetProductionPlanQuery(days), cancellationToken);
        return Ok(result);
    }

    /// <summary>Pronóstico recursivo de demanda a N días (1-30) para planear producción.</summary>
    [HttpGet("forecast")]
    public async Task<ActionResult<DemandForecastResult>> GetForecast(
        [FromQuery] int days = 7,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetDemandForecastQuery(days), cancellationToken);
        return Ok(result);
    }
}
