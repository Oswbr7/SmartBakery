using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;

namespace SmartBakery.Application.Common.Behaviors;

/// <summary>
/// Pipeline de MediatR que registra cada request y su duración.
/// Útil para entender qué casos de uso se ejecutan y cuánto tardan.
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var stopwatch = Stopwatch.StartNew();

        logger.LogInformation("Handling {RequestName}", requestName);

        try
        {
            return await next(cancellationToken);
        }
        finally
        {
            stopwatch.Stop();
            logger.LogInformation("Handled {RequestName} in {ElapsedMilliseconds} ms", requestName, stopwatch.ElapsedMilliseconds);
        }
    }
}
