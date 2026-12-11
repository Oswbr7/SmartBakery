using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Common.Pagination;
using SmartBakery.Application.Models;
using SmartBakery.Application.Models.Commands;
using SmartBakery.Application.Models.Queries;

namespace SmartBakery.API.Controllers;

/// <summary>
/// Gestión de modelos de ML. La API .NET es el único componente que llama
/// al ML Service de Python; el frontend consume estos endpoints.
/// </summary>
[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/[controller]")]
public sealed class ModelsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ModelVersionDto>>> GetModels(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetModelsQuery(), cancellationToken);
        return Ok(result);
    }

    [HttpGet("current")]
    public async Task<ActionResult<MachineLearningModelInfo>> GetCurrentModel(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCurrentModelQuery(), cancellationToken);
        return Ok(result);
    }

    [HttpGet("metrics")]
    public async Task<ActionResult<MachineLearningMetrics>> GetMetrics(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetModelMetricsQuery(), cancellationToken);
        return Ok(result);
    }

    [HttpGet("experiments")]
    public async Task<ActionResult<PagedResult<ExperimentDto>>> GetExperiments(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetExperimentsQuery(page, pageSize), cancellationToken);
        return Ok(result);
    }

    [HttpGet("monitoring")]
    public async Task<ActionResult<ModelMonitoringDto>> GetMonitoring(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetModelMonitoringQuery(), cancellationToken);
        return Ok(result);
    }

    // Entrena y registra un candidato sin cambiar producción.
    [HttpPost("train")]
    public async Task<ActionResult<ModelVersionDto>> TrainModel(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new TrainModelCommand(), cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/promote")]
    public async Task<ActionResult<ModelVersionDto>> PromoteModel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PromoteModelCommand(id), cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<ModelVersionDto>> RejectModel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectModelCommand(id), cancellationToken);
        return Ok(result);
    }
}
