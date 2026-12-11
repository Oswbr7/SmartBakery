using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SmartBakery.IntegrationTests;

/// <summary>Usa el AuthApiFactory para verificar /health contra PostgreSQL real.</summary>
[Collection(IntegrationTestCollection.Name)]
public class HealthEndpointTests(AuthApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_ReturnsOk_WhenDatabaseIsReachable()
    {
        var response = await _client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
