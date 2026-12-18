using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SmartBakery.Application.Auth;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Common.Pagination;
using SmartBakery.Application.Predictions;
using SmartBakery.Domain.Entities;
using SmartBakery.Infrastructure.Persistence;

namespace SmartBakery.IntegrationTests;

/// <summary>Genera predicciones vía API y verifica su persistencia y consulta.</summary>
[Collection(IntegrationTestCollection.Name)]
public class PredictionsFlowTests(AuthApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static string UniqueSuffix() => Guid.NewGuid().ToString("N")[..12];

    [Fact]
    public async Task PredictAndList_FullFlow_Works()
    {
        var email = $"pred-{UniqueSuffix()}@smartbakery.local";
        const string password = "Password123!";
        await _client.PostAsJsonAsync("/api/v1/auth/register",
            new { username = $"pred{UniqueSuffix()}", email, password },
            TestContext.Current.CancellationToken);
        var login = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        var auth = await login.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        Guid productId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var category = Category.Create($"Pred-{UniqueSuffix()}");
            var product = Product.Create(category.Id, $"Pastel Pred-{UniqueSuffix()}", null, 350.00m);
            db.Categories.Add(category);
            db.Products.Add(product);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            productId = product.Id;
        }

        var predictionDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var response = await _client.PostAsJsonAsync("/api/v1/predictions",
            new { productId, date = predictionDate },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var prediction = await response.Content.ReadFromJsonAsync<PredictionDto>(TestContext.Current.CancellationToken);
        Assert.NotNull(prediction);
        Assert.Equal(20.4m, prediction.PredictedQuantity);
        Assert.Equal("v-test", prediction.ModelVersion);

        // Listado filtrado por producto
        var list = await _client.GetFromJsonAsync<PagedResult<PredictionDto>>(
            $"/api/v1/predictions?productId={productId}", TestContext.Current.CancellationToken);
        Assert.Contains(list!.Items, p => p.Id == prediction.Id);

        // Detalle por Id
        var detail = await _client.GetFromJsonAsync<PredictionDto>(
            $"/api/v1/predictions/{prediction.Id}", TestContext.Current.CancellationToken);
        Assert.Equal("Pastel Pred-", detail!.ProductName[..12]);

        // Batch para el dashboard
        var batch = await _client.PostAsJsonAsync("/api/v1/predictions/batch",
            new { date = predictionDate, productIds = new[] { productId } },
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, batch.StatusCode);

        // Pronóstico a 7 días (incluye intervalo P10–P90)
        var forecast = await _client.GetFromJsonAsync<DemandForecastResult>(
            "/api/v1/predictions/forecast?days=7", TestContext.Current.CancellationToken);
        Assert.NotNull(forecast);
        Assert.Equal(7, forecast.Days);
        Assert.Equal(11m, forecast.Products[0].Daily[0].Low);
    }

    [Fact]
    public async Task Predict_UnknownProduct_Returns404()
    {
        var email = $"pred404-{UniqueSuffix()}@smartbakery.local";
        const string password = "Password123!";
        await _client.PostAsJsonAsync("/api/v1/auth/register",
            new { username = $"pred404{UniqueSuffix()}", email, password },
            TestContext.Current.CancellationToken);
        var login = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        var auth = await login.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var response = await _client.PostAsJsonAsync("/api/v1/predictions",
            new { productId = Guid.NewGuid(), date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)) },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
