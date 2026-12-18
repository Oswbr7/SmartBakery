using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Domain.Common;

namespace SmartBakery.API.Middleware;

/// <summary>
/// Convierte cualquier excepción no controlada en una respuesta HTTP
/// estándar (Docs/Architecture.md §27):
/// { "status": 400, "message": "...", "errors": { } }
/// Así ningún controller necesita try/catch propio.
/// </summary>
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task Invoke(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            await HandleExceptionAsync(context, exception);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (status, message, errors) = exception switch
        {
            ValidationException validationException =>
                (StatusCodes.Status400BadRequest, validationException.Message, (object?)validationException.Errors),
            NotFoundException notFoundException =>
                (StatusCodes.Status404NotFound, notFoundException.Message, null),
            UnauthorizedException unauthorizedException =>
                (StatusCodes.Status401Unauthorized, unauthorizedException.Message, null),
            ConflictException conflictException =>
                (StatusCodes.Status409Conflict, conflictException.Message, null),
            MachineLearningException mlException =>
                (StatusCodes.Status502BadGateway, mlException.Message, null),
            DomainException domainException =>
                (StatusCodes.Status400BadRequest, domainException.Message, null),
            _ =>
                (StatusCodes.Status500InternalServerError, "An unexpected error occurred.", null)
        };

        // Los errores 500 se loguean con stack trace; el cliente nunca lo recibe.
        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception while processing {Method} {Path}", context.Request.Method, context.Request.Path);
        else
            logger.LogWarning("Request failed with {Status}: {Message}", status, message);

        context.Response.StatusCode = status;
        var traceId = context.Items[CorrelationIdMiddleware.ItemKey] as string ?? context.TraceIdentifier;
        await context.Response.WriteAsJsonAsync(new { status, message, errors = errors ?? new { }, traceId });
    }
}
