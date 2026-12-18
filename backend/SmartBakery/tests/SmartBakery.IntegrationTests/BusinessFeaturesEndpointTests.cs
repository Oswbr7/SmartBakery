using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using SmartBakery.Application.Auth;
using SmartBakery.Application.Predictions.Queries;
using SmartBakery.Application.Promotions;
using SmartBakery.Application.Products.Queries;
using SmartBakery.Application.Sales;
using SmartBakery.Domain.Entities;
using SmartBakery.Infrastructure.Persistence;

namespace SmartBakery.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class BusinessFeaturesEndpointTests(AuthApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    private static string UniqueSuffix() => Guid.NewGuid().ToString("N")[..12];

    private async Task AuthenticateAsAdminAsync()
    {
        var email = $"biz-{UniqueSuffix()}@smartbakery.local";
        const string password = "Password123!";
        await _client.PostAsJsonAsync("/api/v1/auth/register",
            new { username = $"biz{UniqueSuffix()}", email, password },
            TestContext.Current.CancellationToken);
        var login = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        var auth = await login.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Users.First(u => u.Email == email).ChangeRole(db.Roles.First(r => r.Name == Role.Admin).Id);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var relogin = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        var auth2 = await relogin.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth2!.AccessToken);
    }

    [Fact]
    public async Task Promotions_PriceHistory_AndComparison_WorkEndToEnd()
    {
        await AuthenticateAsAdminAsync();

        // 1. Crear promoción vigente hoy (50% para ganar sobre otras promos del entorno)
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var promoResp = await _client.PostAsJsonAsync("/api/v1/promotions",
            new { name = $"Promo-{UniqueSuffix()}", description = (string?)null, discountPercentage = 50m, startDate = today.AddDays(-1), endDate = today.AddDays(1) },
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, promoResp.StatusCode);
        var promo = await promoResp.Content.ReadFromJsonAsync<PromotionDto>(JsonOptions, TestContext.Current.CancellationToken);

        // 2. Categoría + producto ($200) y venta sin descuento manual
        Guid productId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cat = Category.Create($"Biz-{UniqueSuffix()}");
            var prod = Product.Create(cat.Id, $"Pastel Biz-{UniqueSuffix()}", null, 200m);
            db.Categories.Add(cat);
            db.Products.Add(prod);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            productId = prod.Id;
        }

        var saleResp = await _client.PostAsJsonAsync("/api/v1/sales",
            new { saleDate = DateTime.UtcNow, items = new[] { new { productId, quantity = 2 } } },
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, saleResp.StatusCode);
        var sale = await saleResp.Content.ReadFromJsonAsync<SaleDto>(JsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(sale);
        Assert.Equal(400m, sale.Subtotal);
        Assert.Equal(200m, sale.DiscountAmount);
        Assert.Equal(200m, sale.TotalAmount);
        Assert.Equal(promo!.Id, sale.PromotionId);

        // 3. Cambiar precio y consultar historial
        var realCatId = (await _client.GetFromJsonAsync<Application.Products.ProductDto>($"/api/v1/products/{productId}", TestContext.Current.CancellationToken))!.CategoryId;
        var upd = await _client.PutAsJsonAsync($"/api/v1/products/{productId}",
            new { categoryId = realCatId, name = "Pastel Biz", description = (string?)null, price = 220m },
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, upd.StatusCode);

        var history = await _client.GetFromJsonAsync<List<ProductPriceHistoryDto>>(
            $"/api/v1/products/{productId}/price-history", TestContext.Current.CancellationToken);
        Assert.Contains(history!, h => h.OldPrice == 200m && h.NewPrice == 220m);

        // 4. Serie predicho vs real
        var comparison = await _client.GetFromJsonAsync<List<PredictionComparisonPointDto>>(
            "/api/v1/predictions/comparison?days=7", TestContext.Current.CancellationToken);
        Assert.Equal(7, comparison!.Count);
        Assert.True(comparison[^1].ActualQuantity >= 2);
    }
}
