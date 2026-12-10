using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Infrastructure.MachineLearning;

namespace SmartBakery.UnitTests.MachineLearning;

/// <summary>Handler simulado: captura la request y devuelve una respuesta programada.</summary>
public sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    : HttpMessageHandler
{
    public HttpRequestMessage? LastRequest { get; private set; }
    public string? LastBody { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        return responder(request);
    }
}

public class MachineLearningClientTests
{
    private static MachineLearningClient CreateClient(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://ml-test:8000") },
            NullLogger<MachineLearningClient>.Instance);

    private static HttpResponseMessage JsonResponse(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    [Fact]
    public async Task PredictAsync_MapsFastApiResponse()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(
            """{"prediction": 15.65, "modelVersion": "v1", "algorithm": "random_forest"}"""));
        var client = CreateClient(handler);
        var productId = Guid.NewGuid();
        var date = new DateOnly(2026, 12, 12);

        var result = await client.PredictAsync(productId, date, TestContext.Current.CancellationToken);

        Assert.Equal(15.65m, result.Prediction);
        Assert.Equal("v1", result.ModelVersion);
        Assert.Equal("random_forest", result.Algorithm);

        // El body enviado a Python usa camelCase (productId, date).
        Assert.NotNull(handler.LastBody);
        Assert.Contains($"\"productId\":\"{productId}\"", handler.LastBody);
        Assert.Contains("\"date\":\"2026-12-12\"", handler.LastBody);
    }

    [Fact]
    public async Task GetModelInfoAsync_MapsTrainedAtAndVersion()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(
            """{"version": "v2", "algorithm": "random_forest", "trainedAt": "2026-12-10T16:00:00+00:00", "trainEndDate": "2026-05-12T00:00:00", "bestBy": "val_mae"}"""));
        var client = CreateClient(handler);

        var result = await client.GetModelInfoAsync(TestContext.Current.CancellationToken);

        Assert.Equal("v2", result.Version);
        Assert.Equal("val_mae", result.BestBy);
        Assert.Equal(2026, result.TrainedAt.Year);
    }

    [Fact]
    public async Task TrainAsync_MapsComparisonMetrics()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(
            """{"version": "v3", "algorithm": "linear_regression", "rows": 100, "metrics": {"random_forest": {"val": {"mae": 2.5, "rmse": 3.3, "r2": 0.63}, "test": {"mae": 2.49, "rmse": 3.27, "r2": 0.634}}}}"""));
        var client = CreateClient(handler);

        var result = await client.TrainAsync(TestContext.Current.CancellationToken);

        Assert.Equal("v3", result.Version);
        Assert.Equal(100, result.Rows);
        Assert.Equal(2.49, result.Metrics["random_forest"].Test.Mae);
    }

    [Fact]
    public async Task NonSuccessStatus_ThrowsMachineLearningException()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(
            """{"detail": "No trained model found"}""", HttpStatusCode.NotFound));
        var client = CreateClient(handler);

        var exception = await Assert.ThrowsAsync<MachineLearningException>(() =>
            client.GetModelInfoAsync(TestContext.Current.CancellationToken));

        Assert.Contains("404", exception.Message);
    }

    [Fact]
    public async Task InvalidJson_ThrowsMachineLearningException()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse("no-es-json"));
        var client = CreateClient(handler);

        await Assert.ThrowsAsync<MachineLearningException>(() =>
            client.GetModelInfoAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Timeout_ThrowsMachineLearningException()
    {
        var handler = new ThrowingHttpMessageHandler(new OperationCanceledException("timeout"));
        var client = CreateClient(handler);

        var exception = await Assert.ThrowsAsync<MachineLearningException>(() =>
            client.GetModelInfoAsync(TestContext.Current.CancellationToken));

        Assert.Contains("timed out", exception.Message);
    }

    private sealed class ThrowingHttpMessageHandler(Exception exception) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromException<HttpResponseMessage>(exception);
    }
}
