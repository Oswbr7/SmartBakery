using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SmartBakery.Application.Auth;
using SmartBakery.Application.Dashboard;
using SmartBakery.Domain.Entities;
using SmartBakery.Infrastructure.Persistence;

namespace SmartBakery.IntegrationTests;

/// <summary>Verifica los 4 endpoints del dashboard contra datos reales:
/// registra una venta vía API y comprueba que las agregaciones la reflejan.</summary>
[Collection(IntegrationTestCollection.Name)]
public class DashboardEndpointTests(AuthApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static string UniqueSuffix() => Guid.NewGuid().ToString("N")[..12];

    [Fact]
    public async Task DashboardEndpoints_ReflectRegisteredSale()
    {
        // 1. Sesión de un usuario autenticado (Employee basta: el dashboard es de solo lectura).
        var email = $"dash-{UniqueSuffix()}@smartbakery.local";
        const string password = "Password123!";
        await _client.PostAsJsonAsync("/api/v1/auth/register",
            new { username = $"dash{UniqueSuffix()}", email, password },
            TestContext.Current.CancellationToken);
        var loginResponse = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        // 2. Categoría + producto + venta (directo en BD para la categoría/producto,
        //    la venta sí pasa por la API porque es lo que queremos medir).
        Guid productId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var category = Category.Create($"Dash-{UniqueSuffix()}");
            var product = Product.Create(category.Id, $"Dash Product-{UniqueSuffix()}", null, 200.00m);
            db.Categories.Add(category);
            db.Products.Add(product);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            productId = product.Id;
        }

        var saleResponse = await _client.PostAsJsonAsync("/api/v1/sales",
            new { saleDate = DateTime.UtcNow, items = new[] { new { productId, quantity = 3 } } },
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, saleResponse.StatusCode);

        // 3. Los endpoints del dashboard reflejan la venta de hoy.
        var summary = await _client.GetFromJsonAsync<DashboardSummaryDto>("/api/v1/dashboard/summary",
            TestContext.Current.CancellationToken);
        Assert.NotNull(summary);
        Assert.True(summary.SalesToday >= 1);
        Assert.True(summary.RevenueToday >= 600m);
        Assert.True(summary.ActiveProducts >= 1);

        var overTime = await _client.GetFromJsonAsync<List<SalesOverTimePointDto>>(
            "/api/v1/dashboard/sales-over-time", TestContext.Current.CancellationToken);
        Assert.Contains(overTime!, point => point.Quantity >= 3 && point.Revenue >= 600m);

        var topProducts = await _client.GetFromJsonAsync<List<TopProductDto>>(
            "/api/v1/dashboard/top-products?limit=50", TestContext.Current.CancellationToken);
        Assert.Contains(topProducts!, p => p.ProductId == productId && p.QuantitySold >= 3);

        var byCategory = await _client.GetFromJsonAsync<List<SalesByCategoryDto>>(
            "/api/v1/dashboard/sales-by-category", TestContext.Current.CancellationToken);
        Assert.Contains(byCategory!, c => c.QuantitySold >= 3 && c.Revenue >= 600m);
    }
}
