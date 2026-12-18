using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using SmartBakery.Application.Auth;

namespace SmartBakery.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class SessionEndpointTests(AuthApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static string UniqueSuffix() => Guid.NewGuid().ToString("N")[..12];

    [Fact]
    public async Task Refresh_Logout_AndChangePassword_WorkEndToEnd()
    {
        var email = $"sess-{UniqueSuffix()}@smartbakery.local";
        const string password = "Password123!";
        await _client.PostAsJsonAsync("/api/v1/auth/register",
            new { username = $"sess{UniqueSuffix()}", email, password },
            TestContext.Current.CancellationToken);

        var login = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        var auth = await login.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);
        Assert.False(string.IsNullOrWhiteSpace(auth!.RefreshToken));

        // 1. Rotar refresh token → nuevo par
        var refreshResp = await _client.PostAsJsonAsync("/api/v1/auth/refresh",
            new { refreshToken = auth.RefreshToken }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, refreshResp.StatusCode);
        var rotated = await refreshResp.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);

        // El token viejo ya no sirve
        var reuse = await _client.PostAsJsonAsync("/api/v1/auth/refresh",
            new { refreshToken = auth.RefreshToken }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);

        // 2. Cambiar contraseña → revoca sesiones y exige la nueva
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", rotated!.AccessToken);
        var change = await _client.PostAsJsonAsync("/api/v1/auth/change-password",
            new { currentPassword = password, newPassword = "NewPassword456!" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);

        var revoked = await _client.PostAsJsonAsync("/api/v1/auth/refresh",
            new { refreshToken = rotated.RefreshToken }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);

        var oldLogin = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

        var newLogin = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password = "NewPassword456!" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
        var session = await newLogin.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);

        // 3. Logout revoca el token actual
        var logout = await _client.PostAsJsonAsync("/api/v1/auth/logout",
            new { refreshToken = session!.RefreshToken }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        var afterLogout = await _client.PostAsJsonAsync("/api/v1/auth/refresh",
            new { refreshToken = session.RefreshToken }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
    }
}
