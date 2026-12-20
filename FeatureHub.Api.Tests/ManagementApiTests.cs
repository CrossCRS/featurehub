using System.Net;
using System.Text.Json;

namespace FeatureHub.Api.Tests;

[Collection(ApiCollection.Name)]
public class ManagementApiTests
{
    private readonly ApiFixture _fixture;

    public ManagementApiTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Project_crud_flow_works_with_a_valid_token()
    {
        var client = await AuthenticatedClientAsync();
        var name = $"project-{Guid.NewGuid():N}";

        var id = await TestHelpers.CreateProjectAsync(client, name);

        var byId = await client.GetAsync($"/api/projects/{id}");
        Assert.Equal(HttpStatusCode.OK, byId.StatusCode);
        Assert.Contains(name, await byId.Content.ReadAsStringAsync());

        var all = await client.GetAsync("/api/projects");
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        Assert.Contains(name, await all.Content.ReadAsStringAsync());

        var updatedName = name + "-updated";
        var patch = await client.PatchAsync($"/api/projects/{id}",
            TestHelpers.Json(new { name = updatedName, isActive = true }));
        Assert.Equal(HttpStatusCode.NoContent, patch.StatusCode);

        var updated = await client.GetAsync($"/api/projects/{id}");
        Assert.Contains(updatedName, await updated.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/projects/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/projects/{id}")).StatusCode);
    }

    [Fact]
    public async Task Created_environment_and_flag_are_visible_through_the_public_endpoint()
    {
        var client = await AuthenticatedClientAsync();
        var projectId = await TestHelpers.CreateProjectAsync(client, $"project-{Guid.NewGuid():N}");

        var environmentResponse = await client.PostAsync($"/api/projects/{projectId}/environments",
            TestHelpers.Json(new { name = $"env-{Guid.NewGuid():N}" }));
        Assert.Equal(HttpStatusCode.Created, environmentResponse.StatusCode);
        var environmentId = TestHelpers.IdFromLocation(environmentResponse);

        var environment = await client.GetAsync($"/api/projects/{projectId}/environments/{environmentId}");
        Assert.Equal(HttpStatusCode.OK, environment.StatusCode);
        using var environmentDocument = JsonDocument.Parse(await environment.Content.ReadAsStringAsync());
        var token = environmentDocument.RootElement.GetProperty("token").GetString()!;

        var flagName = $"flag-{Guid.NewGuid():N}";
        var flagResponse = await client.PostAsync(
            $"/api/projects/{projectId}/environments/{environmentId}/featureflags",
            TestHelpers.Json(new { name = flagName, description = "integration flag", value = true }));
        Assert.Equal(HttpStatusCode.Created, flagResponse.StatusCode);
        var flagId = TestHelpers.IdFromLocation(flagResponse);

        var publicBody = await GetPublicBodyAsync(token);
        Assert.Contains(flagName, publicBody);

        var regenerated = await client.PostAsync(
            $"/api/projects/{projectId}/environments/{environmentId}/regenerate-token",
            TestHelpers.Json(new { }));
        Assert.Equal(HttpStatusCode.OK, regenerated.StatusCode);
        using var regeneratedDocument = JsonDocument.Parse(await regenerated.Content.ReadAsStringAsync());
        var newToken = regeneratedDocument.RootElement.GetProperty("token").GetString()!;
        Assert.NotEqual(token, newToken);
        Assert.Contains(flagName, await GetPublicBodyAsync(newToken));
        Assert.Equal(HttpStatusCode.NotFound,
            (await _fixture.CreateClient().GetAsync($"/api/public/{token}")).StatusCode);

        var patch = await client.PatchAsync(
            $"/api/projects/{projectId}/environments/{environmentId}/featureflags/{flagId}",
            TestHelpers.Json(new { value = false }));
        Assert.Equal(HttpStatusCode.NoContent, patch.StatusCode);
        Assert.DoesNotContain(flagName, await GetPublicBodyAsync(newToken));

        Assert.Equal(HttpStatusCode.NoContent,
            (await client.DeleteAsync($"/api/projects/{projectId}/environments/{environmentId}/featureflags/{flagId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.DeleteAsync($"/api/projects/{projectId}/environments/{environmentId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/projects/{projectId}")).StatusCode);
    }

    [Fact]
    public async Task User_cannot_read_another_users_project()
    {
        var owner = await AuthenticatedClientAsync("administrator");
        var projectId = await TestHelpers.CreateProjectAsync(owner, $"project-{Guid.NewGuid():N}");

        var otherUser = await AuthenticatedClientAsync("user");
        Assert.Equal(HttpStatusCode.Forbidden, (await otherUser.GetAsync($"/api/projects/{projectId}")).StatusCode);

        await owner.DeleteAsync($"/api/projects/{projectId}");
    }

    [Fact]
    public async Task Create_project_with_empty_name_returns_bad_request()
    {
        var client = await AuthenticatedClientAsync();

        var response = await client.PostAsync("/api/projects", TestHelpers.Json(new { name = "" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<HttpClient> AuthenticatedClientAsync(string username = "administrator")
    {
        var client = _fixture.CreateClient();
        TestHelpers.Authenticate(client, await TestHelpers.LoginAsync(client, username));
        return client;
    }

    private async Task<string> GetPublicBodyAsync(string token)
    {
        var response = await _fixture.CreateClient().GetAsync($"/api/public/{token}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }
}
