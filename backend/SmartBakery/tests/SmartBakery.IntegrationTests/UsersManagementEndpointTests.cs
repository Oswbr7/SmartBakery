using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using SmartBakery.Application.Auth;
using SmartBakery.Application.Users;
using SmartBakery.Domain.Entities;
using SmartBakery.Infrastructure.Persistence;

namespace SmartBakery.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class UsersManagementEndpointTests(AuthApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    private static string UniqueSuffix() => Guid.NewGuid().ToString("N")[..12];

    private async Task<(string Email, Guid UserId, string Password)> CreateUserAsync(string roleName = Role.Employee)
    {
        var email = $"usr-{UniqueSuffix()}@smartbakery.local";
        const string password = "Password123!";
        var reg = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new { username = $"usr{UniqueSuffix()}", email, password },
            TestContext.Current.CancellationToken);
        var user = await reg.Content.ReadFromJsonAsync<UserDto>(TestContext.Current.CancellationToken);

        if (roleName == Role.Admin)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entity = db.Users.Find(user!.Id)!;
            entity.ChangeRole(db.Roles.First(r => r.Name == Role.Admin).Id);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        return (email, user!.Id, password);
    }

    private async Task<string> LoginTokenAsync(string email, string password)
    {
        var login = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        var auth = await login.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);
        return auth!.AccessToken;
    }

    [Fact]
    public async Task Admin_CanListUsers_ChangeRole_AndToggleStatus()
    {
        var admin = await CreateUserAsync(Role.Admin);
        var target = await CreateUserAsync(Role.Employee);

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await LoginTokenAsync(admin.Email, admin.Password));

        var list = await _client.GetFromJsonAsync<List<UserManagementDto>>("/api/v1/users", JsonOptions, TestContext.Current.CancellationToken);
        Assert.Contains(list!, u => u.Id == target.UserId && u.Role == Role.Employee);

        var roleResp = await _client.PatchAsJsonAsync($"/api/v1/users/{target.UserId}/role",
            new { role = Role.Admin }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, roleResp.StatusCode);

        var statusResp = await _client.PatchAsJsonAsync($"/api/v1/users/{target.UserId}/status",
            new { isActive = false }, TestContext.Current.CancellationToken);
        var deactivated = await statusResp.Content.ReadFromJsonAsync<UserManagementDto>(JsonOptions, TestContext.Current.CancellationToken);
        Assert.False(deactivated!.IsActive);

        // El usuario desactivado ya no puede hacer login
        var loginResp = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email = target.Email, password = target.Password }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, loginResp.StatusCode);
    }

    [Fact]
    public async Task Admin_CannotDemoteSelf_AndEmployeeGets403()
    {
        var admin = await CreateUserAsync(Role.Admin);
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await LoginTokenAsync(admin.Email, admin.Password));

        var selfDemote = await _client.PatchAsJsonAsync($"/api/v1/users/{admin.UserId}/role",
            new { role = Role.Employee }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, selfDemote.StatusCode);

        var emp = await CreateUserAsync(Role.Employee);
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await LoginTokenAsync(emp.Email, emp.Password));
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/v1/users", TestContext.Current.CancellationToken)).StatusCode);
    }
}
