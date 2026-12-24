using System.Net;
using System.Text.Json;
using FeatureHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FeatureHub.Api.Tests;

[Collection(ApiCollection.Name)]
public class ProjectLifecyclePublicFlagTests
{
    private readonly ApiFixture _fixture;
    private static string? _administratorToken;

    public ProjectLifecyclePublicFlagTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Deactivating_project_revokes_public_flags_and_reactivating_restores_them()
    {
        var client = await AuthenticatedClientAsync();
        var (projectId, _, token, flagName) = await CreateProjectWithEnvironmentAndFlagAsync(client);

        Assert.Contains(flagName, await GetPublicBodyAsync(token));

        var deactivate = await client.PatchAsync($"/api/projects/{projectId}",
            TestHelpers.Json(new { isActive = false }));
        Assert.Equal(HttpStatusCode.NoContent, deactivate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _fixture.CreateClient().GetAsync($"/api/public/{token}")).StatusCode);

        var reactivate = await client.PatchAsync($"/api/projects/{projectId}",
            TestHelpers.Json(new { isActive = true }));
        Assert.Equal(HttpStatusCode.NoContent, reactivate.StatusCode);
        Assert.Contains(flagName, await GetPublicBodyAsync(token));
    }

    [Fact]
    public async Task Deleting_project_revokes_public_flags_and_cascades_to_children()
    {
        var client = await AuthenticatedClientAsync();
        var (projectId, environmentId, token, flagName) = await CreateProjectWithEnvironmentAndFlagAsync(client);

        Assert.Contains(flagName, await GetPublicBodyAsync(token));

        var delete = await client.DeleteAsync($"/api/projects/{projectId}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _fixture.CreateClient().GetAsync($"/api/public/{token}")).StatusCode);

        await using var db = CreateDbContext();
        var environment = await db.Environments
            .IgnoreQueryFilters(["SoftDeleteFilter"])
            .SingleAsync(e => e.Id == environmentId);
        var flags = await db.FeatureFlags
            .IgnoreQueryFilters(["SoftDeleteFilter"])
            .Where(f => f.EnvironmentId == environmentId)
            .ToListAsync();

        Assert.True(environment.IsDeleted);
        Assert.NotEmpty(flags);
        Assert.All(flags, f => Assert.True(f.IsDeleted));
    }

    [Fact]
    public async Task Deleting_one_project_does_not_affect_another_projects_public_token()
    {
        var client = await AuthenticatedClientAsync();
        var (projectIdToDelete, _, tokenToDelete, _) = await CreateProjectWithEnvironmentAndFlagAsync(client);
        var (_, _, survivingToken, survivingFlagName) = await CreateProjectWithEnvironmentAndFlagAsync(client);

        var delete = await client.DeleteAsync($"/api/projects/{projectIdToDelete}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound,
            (await _fixture.CreateClient().GetAsync($"/api/public/{tokenToDelete}")).StatusCode);
        Assert.Contains(survivingFlagName, await GetPublicBodyAsync(survivingToken));
    }

    [Fact]
    public async Task Deleting_environment_revokes_public_flags_and_cascades_to_its_flags()
    {
        var client = await AuthenticatedClientAsync();
        var (projectId, environmentId, token, flagName) = await CreateProjectWithEnvironmentAndFlagAsync(client);

        Assert.Contains(flagName, await GetPublicBodyAsync(token));

        var delete = await client.DeleteAsync($"/api/projects/{projectId}/environments/{environmentId}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _fixture.CreateClient().GetAsync($"/api/public/{token}")).StatusCode);

        await using var db = CreateDbContext();
        var flags = await db.FeatureFlags
            .IgnoreQueryFilters(["SoftDeleteFilter"])
            .Where(f => f.EnvironmentId == environmentId)
            .ToListAsync();

        Assert.NotEmpty(flags);
        Assert.All(flags, f => Assert.True(f.IsDeleted));
    }

    private async Task<HttpClient> AuthenticatedClientAsync()
    {
        var client = _fixture.CreateClient();
        _administratorToken ??= await TestHelpers.LoginAsync(client, "administrator");
        TestHelpers.Authenticate(client, _administratorToken);
        return client;
    }

    private async Task<(int ProjectId, int EnvironmentId, string Token, string FlagName)>
        CreateProjectWithEnvironmentAndFlagAsync(HttpClient client)
    {
        var projectId = await TestHelpers.CreateProjectAsync(client, $"project-{Guid.NewGuid():N}");

        var environmentResponse = await client.PostAsync($"/api/projects/{projectId}/environments",
            TestHelpers.Json(new { name = $"env-{Guid.NewGuid():N}" }));
        Assert.Equal(HttpStatusCode.Created, environmentResponse.StatusCode);
        var environmentId = TestHelpers.IdFromLocation(environmentResponse);

        var environmentRead = await client.GetAsync($"/api/projects/{projectId}/environments/{environmentId}");
        Assert.Equal(HttpStatusCode.OK, environmentRead.StatusCode);
        using var document = JsonDocument.Parse(await environmentRead.Content.ReadAsStringAsync());
        var token = document.RootElement.GetProperty("token").GetString()!;

        var flagName = $"flag-{Guid.NewGuid():N}";
        var flagResponse = await client.PostAsync(
            $"/api/projects/{projectId}/environments/{environmentId}/featureflags",
            TestHelpers.Json(new { name = flagName, description = "lifecycle test flag", value = true }));
        Assert.Equal(HttpStatusCode.Created, flagResponse.StatusCode);

        return (projectId, environmentId, token, flagName);
    }

    private ApplicationDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_fixture.ConnectionString)
            .Options;
        return new ApplicationDbContext(options);
    }

    private async Task<string> GetPublicBodyAsync(string token)
    {
        var response = await _fixture.CreateClient().GetAsync($"/api/public/{token}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }
}
