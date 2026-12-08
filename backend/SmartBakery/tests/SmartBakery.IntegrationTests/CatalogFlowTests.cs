using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SmartBakery.Application.Auth;
using SmartBakery.Application.Categories;
using SmartBakery.Application.Common.Pagination;
using SmartBakery.Application.Products;
using SmartBakery.Domain.Entities;
using SmartBakery.Infrastructure.Persistence;

namespace SmartBakery.IntegrationTests;

/// <summary>
/// Flujo completo de catálogo: un Admin crea categorías y productos,
/// los actualiza y cambia su estado. Reutiliza la base de datos de tests
/// del AuthApiFactory.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class CatalogFlowTests(AuthApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static string UniqueSuffix() => Guid.NewGuid().ToString("N")[..12];

    /// <summary>Registra un usuario, lo promueve a Admin en la BD y devuelve un cliente con su token.</summary>
    private async Task AuthenticateAsAdminAsync()
    {
        var email = $"admin-{UniqueSuffix()}@smartbakery.local";
        const string password = "Password123!";

        var registerResponse = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new { username = $"admin{UniqueSuffix()}", email, password },
            TestContext.Current.CancellationToken);
        var user = await registerResponse.Content.ReadFromJsonAsync<UserDto>(TestContext.Current.CancellationToken);

        // El registro siempre crea Employees; la promoción a Admin se hace
        // directo en la BD (la gestión de usuarios es una fase posterior).
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entity = await db.Users.FindAsync([user!.Id], TestContext.Current.CancellationToken);
            var adminRole = db.Roles.First(r => r.Name == Role.Admin);
            entity!.ChangeRole(adminRole.Id);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // Login DESPUÉS de la promoción: el token lleva el rol en un claim.
        var loginResponse = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
    }

    [Fact]
    public async Task CategoryAndProduct_FullCrudFlow_Works()
    {
        await AuthenticateAsAdminAsync();

        // Crear categoría → 201
        var categoryResponse = await _client.PostAsJsonAsync("/api/v1/categories",
            new { name = $"Pasteles-{UniqueSuffix()}", description = "Pasteles completos" },
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, categoryResponse.StatusCode);
        var category = await categoryResponse.Content.ReadFromJsonAsync<CategoryDto>(TestContext.Current.CancellationToken);

        // Crear producto → 201
        var productResponse = await _client.PostAsJsonAsync("/api/v1/products",
            new { categoryId = category!.Id, name = $"Pastel-{UniqueSuffix()}", description = (string?)null, price = 350.00m },
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, productResponse.StatusCode);
        var product = await productResponse.Content.ReadFromJsonAsync<ProductDto>(TestContext.Current.CancellationToken);
        Assert.Equal(category.Id, product!.CategoryId);
        Assert.Equal(category.Name, product.CategoryName);

        // Actualizar producto (precio nuevo) → 200
        var updateResponse = await _client.PutAsJsonAsync($"/api/v1/products/{product.Id}",
            new { categoryId = category.Id, name = product.Name, description = "Receta nueva", price = 380.00m },
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<ProductDto>(TestContext.Current.CancellationToken);
        Assert.Equal(380.00m, updated!.Price);

        // Desactivar producto → 200 con isActive = false
        var statusResponse = await _client.PatchAsJsonAsync($"/api/v1/products/{product.Id}/status",
            new { isActive = false }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
        var deactivated = await statusResponse.Content.ReadFromJsonAsync<ProductDto>(TestContext.Current.CancellationToken);
        Assert.False(deactivated!.IsActive);

        // El listado filtrado por categoría lo encuentra
        var listResponse = await _client.GetFromJsonAsync<PagedResult<ProductDto>>(
            $"/api/v1/products?categoryId={category.Id}", TestContext.Current.CancellationToken);
        Assert.Contains(listResponse!.Items, p => p.Id == product.Id);

        // Actualizar categoría → 200
        var categoryUpdateResponse = await _client.PutAsJsonAsync($"/api/v1/categories/{category.Id}",
            new { name = category.Name, description = "Descripción actualizada" },
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, categoryUpdateResponse.StatusCode);
    }

    [Fact]
    public async Task CreateProduct_AsEmployee_Returns403()
    {
        var email = $"emp-{UniqueSuffix()}@smartbakery.local";
        const string password = "Password123!";

        await _client.PostAsJsonAsync("/api/v1/auth/register",
            new { username = $"emp{UniqueSuffix()}", email, password },
            TestContext.Current.CancellationToken);
        var loginResponse = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var response = await _client.PostAsJsonAsync("/api/v1/products",
            new { categoryId = Guid.NewGuid(), name = "Pastel", description = (string?)null, price = 100m },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateCategory_DuplicateName_Returns409()
    {
        await AuthenticateAsAdminAsync();

        var name = $"Duplicada-{UniqueSuffix()}";
        var first = await _client.PostAsJsonAsync("/api/v1/categories",
            new { name, description = (string?)null }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await _client.PostAsJsonAsync("/api/v1/categories",
            new { name, description = (string?)null }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }
}
