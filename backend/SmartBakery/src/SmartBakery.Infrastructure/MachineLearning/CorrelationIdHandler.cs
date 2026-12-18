using SmartBakery.Application.Common.Interfaces;

namespace SmartBakery.Infrastructure.MachineLearning;

/// <summary>
/// Propaga el X-Correlation-Id del request en curso hacia el ML Service
/// sin mutar DefaultRequestHeaders (seguro entre threads).
/// </summary>
public sealed class CorrelationIdHandler(ICorrelationIdAccessor correlationAccessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var correlationId = correlationAccessor.GetCorrelationId();
        if (!string.IsNullOrWhiteSpace(correlationId))
            request.Headers.TryAddWithoutValidation("X-Correlation-Id", correlationId);

        return base.SendAsync(request, cancellationToken);
    }
}
