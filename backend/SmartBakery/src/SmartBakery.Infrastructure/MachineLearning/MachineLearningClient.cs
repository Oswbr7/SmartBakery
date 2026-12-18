using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;

namespace SmartBakery.Infrastructure.MachineLearning;

/// <summary>
/// Cliente HTTP tipado hacia FastAPI (Roadmap Fase 9).
/// - Timeout configurado en el HttpClient.
/// - Errores HTTP, timeouts y JSON inválido se traducen a MachineLearningException.
/// - Si está configurada, envía el header X-Api-Key para comunicación interna.
/// - CorrelationIdHandler propaga X-Correlation-Id en cada request.
/// </summary>
public sealed class MachineLearningClient(HttpClient httpClient, ILogger<MachineLearningClient> logger)
    : IMachineLearningClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task<MachineLearningPrediction> PredictAsync(Guid productId, DateOnly date, CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(
            () => httpClient.PostAsJsonAsync("/predict", new { productId, date }, JsonOptions, cancellationToken),
            cancellationToken);

        return await ReadAsync<MachineLearningPrediction>(response, cancellationToken);
    }

    public async Task<DemandForecastResult> ForecastAsync(int days, IReadOnlyList<Guid>? productIds = null, CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(
            () => httpClient.PostAsJsonAsync("/forecast", new { days, productIds }, JsonOptions, cancellationToken),
            cancellationToken);

        return await ReadAsync<DemandForecastResult>(response, cancellationToken);
    }

    public async Task<MachineLearningModelInfo> GetModelInfoAsync(CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(() => httpClient.GetAsync("/model", cancellationToken), cancellationToken);
        return await ReadAsync<MachineLearningModelInfo>(response, cancellationToken);
    }

    public async Task<MachineLearningMetrics> GetMetricsAsync(CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(() => httpClient.GetAsync("/metrics", cancellationToken), cancellationToken);
        return await ReadAsync<MachineLearningMetrics>(response, cancellationToken);
    }

    public async Task<MachineLearningTrainingResult> TrainAsync(CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(
            () => httpClient.PostAsync("/train", content: null, cancellationToken),
            cancellationToken);

        return await ReadAsync<MachineLearningTrainingResult>(response, cancellationToken);
    }

    public async Task<MachineLearningModelInfo> PromoteModelAsync(string version, CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(
            () => httpClient.PostAsync($"/models/{Uri.EscapeDataString(version)}/promote", content: null, cancellationToken),
            cancellationToken);

        return await ReadAsync<MachineLearningModelInfo>(response, cancellationToken);
    }

    public async Task RejectModelAsync(string version, CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(
            () => httpClient.PostAsync($"/models/{Uri.EscapeDataString(version)}/reject", content: null, cancellationToken),
            cancellationToken);

        response.Dispose();
    }

    private async Task<HttpResponseMessage> SendAsync(Func<Task<HttpResponseMessage>> send, CancellationToken cancellationToken)
    {
        try
        {
            var response = await send();
            if (response.IsSuccessStatusCode)
                return response;

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            logger.LogWarning("ML Service returned {StatusCode}: {Body}", (int)response.StatusCode, body);
            throw new MachineLearningException($"ML Service error ({(int)response.StatusCode}): {body}");
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "ML Service request timed out.");
            throw new MachineLearningException("The ML Service request timed out.", ex);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "ML Service is unreachable.");
            throw new MachineLearningException("The ML Service is unreachable.", ex);
        }
    }

    private async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var result = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken)
                ?? throw new MachineLearningException("The ML Service returned an empty response.");

            response.Dispose();
            return result;
        }
        catch (JsonException ex)
        {
            response.Dispose();
            logger.LogError(ex, "Failed to deserialize ML Service response into {Type}.", typeof(T).Name);
            throw new MachineLearningException("Invalid response format from the ML Service.", ex);
        }
    }
}
