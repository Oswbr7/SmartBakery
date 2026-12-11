using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using SmartBakery.Application.Auth;
using SmartBakery.Application.Common.Pagination;
using SmartBakery.Application.Models;
using SmartBakery.Application.Models.Queries;
using SmartBakery.Domain.Entities;
using SmartBakery.Domain.Enums;
using SmartBakery.Infrastructure.Persistence;

namespace SmartBakery.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class ModelsLifecycleTests(AuthApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    private static string UniqueSuffix() => Guid.NewGuid().ToString("N")[..12];

    private async Task AuthenticateAsAdminAsync()
    {
        var email = $"mod-{UniqueSuffix()}@smartbakery.local";
        const string password = "Password123!";
        await _client.PostAsJsonAsync("/api/v1/auth/register",
            new { username = $"mod{UniqueSuffix()}", email, password },
            TestContext.Current.CancellationToken);

        var login = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        var auth = await login.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var me = db.Users.First(u => u.Email == email);
        me.ChangeRole(db.Roles.First(r => r.Name == Role.Admin).Id);
        // Limpiar producción previa y el candidato fijo del stub para probar
        // promoción directa sin chocar con el índice único de versión.
        foreach (var prod in db.ModelVersions.Where(m => m.Status == ModelStatus.Production))
            prod.Retire();
        db.ModelVersions.RemoveRange(db.ModelVersions.Where(m => m.Version == "v-candidate"));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Re-login: el token nuevo lleva el claim role=Admin.
        var relogin = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        var auth2 = await relogin.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth2!.AccessToken);
    }

    [Fact]
    public async Task TrainPromoteAndList_FullLifecycle_Works()
    {
        await AuthenticateAsAdminAsync();

        var train = await _client.PostAsync("/api/v1/models/train", content: null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, train.StatusCode);
        var candidate = await train.Content.ReadFromJsonAsync<ModelVersionDto>(JsonOptions, TestContext.Current.CancellationToken);
        Assert.NotNull(candidate);
        Assert.Equal(ModelStatus.Candidate, candidate.Status);
        Assert.Equal(2.2, candidate.Mae);

        var promote = await _client.PostAsync($"/api/v1/models/{candidate.Id}/promote", content: null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, promote.StatusCode);
        var promoted = await promote.Content.ReadFromJsonAsync<ModelVersionDto>(JsonOptions, TestContext.Current.CancellationToken);
        Assert.Equal(ModelStatus.Production, promoted!.Status);

        var list = await _client.GetFromJsonAsync<List<ModelVersionDto>>("/api/v1/models", JsonOptions, TestContext.Current.CancellationToken);
        Assert.Contains(list!, m => m.Id == candidate.Id && m.Status == ModelStatus.Production);

        // MLOps: el experimento quedó registrado y el monitoreo responde.
        var experiments = await _client.GetFromJsonAsync<PagedResult<ExperimentDto>>(
            "/api/v1/models/experiments", JsonOptions, TestContext.Current.CancellationToken);
        Assert.Contains(experiments!.Items, e => e.DatasetVersion == "sha256:test-dataset" && e.BestAlgorithm == "random_forest");

        var monitoring = await _client.GetFromJsonAsync<ModelMonitoringDto>(
            "/api/v1/models/monitoring", TestContext.Current.CancellationToken);
        Assert.NotNull(monitoring);
    }

    [Fact]
    public async Task ModelsEndpoints_AsEmployee_Return403()
    {
        var email = $"empmod-{UniqueSuffix()}@smartbakery.local";
        const string password = "Password123!";
        await _client.PostAsJsonAsync("/api/v1/auth/register",
            new { username = $"empmod{UniqueSuffix()}", email, password },
            TestContext.Current.CancellationToken);
        var login = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password }, TestContext.Current.CancellationToken);
        var auth = await login.Content.ReadFromJsonAsync<AuthResponseDto>(TestContext.Current.CancellationToken);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/v1/models", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.PostAsync("/api/v1/models/train", null, TestContext.Current.CancellationToken)).StatusCode);
    }
}
