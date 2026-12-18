using SmartBakery.Application.Common.Interfaces;

namespace SmartBakery.API.Middleware;

/// <summary>Implementación de ICorrelationIdAccessor sobre HttpContext.Items.</summary>
public sealed class HttpCorrelationIdAccessor(IHttpContextAccessor httpContextAccessor) : ICorrelationIdAccessor
{
    public string? GetCorrelationId() =>
        httpContextAccessor.HttpContext?.Items[CorrelationIdMiddleware.ItemKey] as string;
}
