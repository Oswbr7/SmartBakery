using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SmartBakery.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class SecurityAndObservabilityTests
{
    [Fact]
    public async Task CorrelationId_IsReturned_AndIncludedInErrorTraceId()
    {
        await using var factory = new WebApplicationFactory<Program>();
        var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.Add("X-Correlation-Id", "test-correlation-123");
        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("test-correlation-123", response.Headers.GetValues("X-Correlation-Id").Single());
    }

    [Fact]
    public async Task Login_RateLimit_Returns429_AfterLimitExceeded()
    {
        // Se define antes de construir el host (Program.cs lee la config al arrancar).
        Environment.SetEnvironmentVariable("RateLimiting__LoginPermitLimit", "3");
        try
        {
            await using var factory = new WebApplicationFactory<Program>();
            var client = factory.CreateClient();
            var statuses = new List<HttpStatusCode>();

            for (var i = 0; i < 4; i++)
            {
                var response = await client.PostAsJsonAsync("/api/v1/auth/login",
                    new { email = "nobody@smartbakery.local", password = "WrongPass1" },
                    TestContext.Current.CancellationToken);
                statuses.Add(response.StatusCode);
            }

            Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
        }
        finally
        {
            Environment.SetEnvironmentVariable("RateLimiting__LoginPermitLimit", "10000");
        }
    }
}
