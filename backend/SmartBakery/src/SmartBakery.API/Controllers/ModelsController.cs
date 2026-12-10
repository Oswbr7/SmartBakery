using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Models.Commands;
using SmartBakery.Application.Models.Queries;

namespace SmartBakery.API.Controllers;

/// <summary>
/// Gestión de modelos de ML. La API .NET es el único componente que llama
/// al ML Service de Python; el frontend consume estos endpoints.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/[controller]")]
public sealed class ModelsController(ISender sender) : ControllerBase
{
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

    // Re-entrenar el modelo es una operación de administración.
    [Authorize(Roles = "Admin")]
    [HttpPost("train")]
    public async Task<ActionResult<MachineLearningTrainingResult>> TrainModel(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new TrainModelCommand(), cancellationToken);
        return Ok(result);
    }
}
