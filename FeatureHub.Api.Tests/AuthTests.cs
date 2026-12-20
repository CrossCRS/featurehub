using System.Net;
using System.Text.Json;

namespace FeatureHub.Api.Tests;

[Collection(ApiCollection.Name)]
public class AuthTests
{
    private readonly ApiFixture _fixture;

    public AuthTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Login_with_valid_credentials_returns_tokens()
    {
        var client = _fixture.CreateClient();

        var response = await client.PostAsync("/api/auth/login",
            TestHelpers.Json(new { username = "demo", password = TestHelpers.Password }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("accessToken").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("refreshToken").GetString()));
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_unauthorized()
    {
        var client = _fixture.CreateClient();

        var response = await client.PostAsync("/api/auth/login",
            TestHelpers.Json(new { username = "demo", password = "wrong-password" }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Protected_endpoint_without_token_returns_unauthorized()
    {
        var client = _fixture.CreateClient();

        var response = await client.GetAsync("/api/projects");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_with_invalid_tokens_returns_unauthorized()
    {
        var client = _fixture.CreateClient();

        var response = await client.PostAsync("/api/auth/refresh",
            TestHelpers.Json(new { expiredAccessToken = "invalid", refreshToken = "invalid" }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
