using System.Net;
using System.Text.Json;

namespace FeatureHub.Api.Tests;

[Collection(ApiCollection.Name)]
public class QueryValidationTests
{
    private readonly ApiFixture _fixture;

    public QueryValidationTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Get_project_with_zero_id_returns_validation_problem_details()
    {
        var client = await AuthenticatedClientAsync();

        var response = await client.GetAsync("/api/projects/0");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal(400, root.GetProperty("status").GetInt32());
        Assert.Equal("One or more validation errors occurred.", root.GetProperty("title").GetString());
        var errors = root.GetProperty("errors");
        Assert.Contains("Project ID must be greater than 0.", errors.GetProperty("Id").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task Get_public_flags_with_overlong_token_returns_validation_problem_details()
    {
        var client = _fixture.CreateClient();

        var response = await client.GetAsync($"/api/public/{new string('x', 101)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = document.RootElement.GetProperty("errors");
        Assert.Contains("Environment token must not exceed 100 characters.",
            errors.GetProperty("EnvironmentToken").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task Get_public_flags_with_overlong_client_hash_returns_validation_problem_details()
    {
        var client = _fixture.CreateClient();

        var response = await client.GetAsync($"/api/public/{ApiFixture.DemoToken}?clientHash={new string('a', 65)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = document.RootElement.GetProperty("errors");
        Assert.Contains("Client hash must not exceed 64 characters.",
            errors.GetProperty("ClientHash").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task Command_validation_still_runs_once()
    {
        var client = await AuthenticatedClientAsync();

        var response = await client.PostAsync("/api/projects", TestHelpers.Json(new { name = "" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = document.RootElement.GetProperty("errors");
        Assert.Single(errors.EnumerateObject());
        Assert.Equal(["Project name is required."],
            errors.GetProperty("Name").EnumerateArray().Select(e => e.GetString()));
    }

    private async Task<HttpClient> AuthenticatedClientAsync()
    {
        var client = _fixture.CreateClient();
        TestHelpers.Authenticate(client, await TestHelpers.LoginAsync(client));
        return client;
    }
}
