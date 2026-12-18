using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using NSubstitute;
using SmartBakery.Application.Auth;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Infrastructure.Persistence;

namespace SmartBakery.IntegrationTests;

/// <summary>
/// Levanta la API completa contra una base de datos dedicada a tests
/// (smart_bakery_tests), creada y migrada automáticamente. La conexión base
/// sale de la variable de entorno (CI) o de los user-secrets (desarrollo
/// local); solo se cambia el nombre de la base de datos.
/// </summary>
public sealed class AuthApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string TestDatabase = "smart_bakery_tests";

    public AuthApiFactory()
    {
        var baseConnectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? new ConfigurationBuilder()
                .AddUserSecrets("smart-bakery-api")
                .Build()
                .GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("No base connection string available for integration tests.");

        var testConnectionString = new NpgsqlConnectionStringBuilder(baseConnectionString)
        {
            Database = TestDatabase
        }.ConnectionString;

        // WebApplicationFactory construye el host de forma diferida, así que
        // definir las variables aquí (antes del primer CreateClient) es seguro.
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", testConnectionString);
        Environment.SetEnvironmentVariable("Jwt__Secret", "integration-tests-secret-key-0123456789abcdef");
        // La suite de integración hace muchos logins desde 127.0.0.1 en <1 min.
        Environment.SetEnvironmentVariable("RateLimiting__LoginPermitLimit", "10000");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Los tests de integración no dependen de que el proceso Python esté
        // levantado: se sustituye IMachineLearningClient por un stub NSubstitute.
        builder.ConfigureServices(services =>
        {
            var mlClient = Substitute.For<IMachineLearningClient>();
            mlClient.GetModelInfoAsync(Arg.Any<CancellationToken>())
                .Returns(new MachineLearningModelInfo("v-test", "random_forest", DateTimeOffset.UtcNow, "2026-05-12T00:00:00", "val_mae"));
            mlClient.PredictAsync(Arg.Any<Guid>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
                .Returns(new MachineLearningPrediction(20.4m, "v-test", "random_forest", 16m, 25m));
            mlClient.ForecastAsync(Arg.Any<int>(), Arg.Any<IReadOnlyList<Guid>?>(), Arg.Any<CancellationToken>())
                .Returns(call => new DemandForecastResult(
                    new DateOnly(2026, 12, 12), call.ArgAt<int>(0), "random_forest", "v-test",
                    [new ProductDemandForecast(Guid.NewGuid(), "Pastel Test", 100m, 80m, 120m,
                        [new ForecastDayPoint(new DateOnly(2026, 12, 12), 14.3m, 11m, 18m)])]));
            mlClient.TrainAsync(Arg.Any<CancellationToken>())
                .Returns(new MachineLearningTrainingResult("v-candidate", "random_forest", 1000,
                    new Dictionary<string, ModelSplitMetrics>
                    {
                        ["random_forest"] = new(new ModelMetricValues(2.1, 3.0, 0.65), new ModelMetricValues(2.2, 3.2, 0.63)),
                    },
                    "sha256:test-dataset",
                    ["day_of_week", "lag_1"],
                    new Dictionary<string, Dictionary<string, object>> { ["random_forest"] = new() { ["n_estimators"] = 10 } }));
            mlClient.PromoteModelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(call => new MachineLearningModelInfo(call.ArgAt<string>(0), "random_forest", DateTimeOffset.UtcNow, "2026-12-01", "val_mae"));

            services.RemoveAll<IMachineLearningClient>();
            services.AddSingleton(mlClient);
        });
    }

    public async ValueTask InitializeAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
    }

    public new ValueTask DisposeAsync()
    {
        base.Dispose();
        return ValueTask.CompletedTask;
    }
}

[Collection(IntegrationTestCollection.Name)]
public class AuthFlowTests(AuthApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    // Email/username únicos por ejecución: la base de datos de tests persiste
    // entre corridas y tiene índices únicos.
    private static string UniqueSuffix() => Guid.NewGuid().ToString("N")[..12];

    private async Task<(string Email, string Password)> RegisterAsync()
    {
        var email = $"user-{UniqueSuffix()}@smartbakery.local";
        const string password = "Password123!";

        var response = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new { username = $"user{UniqueSuffix()}", email, password },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var user = await response.Content.ReadFromJsonAsync<UserDto>(TestContext.Current.CancellationToken);
        Assert.NotNull(user);
        Assert.Equal(email, user.Email);
        Assert.Equal("Employee", user.Role);

        return (email, password);
    }

    [Fact]
    public async Task RegisterLoginAndMe_FullFlow_Works()
    {
        var (email, password) = await RegisterAsync();

        // Login → token
        var loginResponse = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);
        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth.AccessToken));

        // /me con token → 200
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var meResponse = await _client.GetAsync("/api/v1/auth/me", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        var me = await meResponse.Content.ReadFromJsonAsync<UserDto>(TestContext.Current.CancellationToken);
        Assert.Equal(email, me!.Email);
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401()
    {
        var response = await _client.GetAsync("/api/v1/auth/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Returns409()
    {
        var (email, password) = await RegisterAsync();

        var response = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new { username = $"user{UniqueSuffix()}", email, password },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        var (email, _) = await RegisterAsync();

        var response = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password = "WrongPassword1" }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateSale_WithToken_UsesAuthenticatedUser()
    {
        var (email, password) = await RegisterAsync();
        var loginResponse = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        // Categoría y producto necesitan rol Admin; se crean directo en la BD
        // para probar solo el flujo de venta con usuario autenticado.
        Guid productId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var category = SmartBakery.Domain.Entities.Category.Create($"Cat-{UniqueSuffix()}");
            var product = SmartBakery.Domain.Entities.Product.Create(category.Id, $"Prod-{UniqueSuffix()}", null, 100.00m);
            db.Categories.Add(category);
            db.Products.Add(product);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            productId = product.Id;
        }

        var saleResponse = await _client.PostAsJsonAsync("/api/v1/sales",
            new
            {
                saleDate = DateTime.UtcNow,
                items = new[] { new { productId, quantity = 2 } }
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, saleResponse.StatusCode);

        var sale = await saleResponse.Content.ReadFromJsonAsync<Application.Sales.SaleDto>(TestContext.Current.CancellationToken);
        Assert.NotNull(sale);
        // Subtotal bruto: puede haber promociones activas creadas por otros tests.
        Assert.Equal(200.00m, sale.Subtotal);

        var meResponse = await _client.GetAsync("/api/v1/auth/me", TestContext.Current.CancellationToken);
        var me = await meResponse.Content.ReadFromJsonAsync<UserDto>(TestContext.Current.CancellationToken);
        Assert.Equal(me!.Id, sale.UserId);
    }
}
