using System.Net;
using System.Text.Json;
using FeatureHub.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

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

    [Fact]
    public async Task Five_failed_logins_lock_the_account_and_return_429_with_retry_after()
    {
        var username = $"locked-{Guid.NewGuid():N}";
        await CreateUserAsync(username);

        var client = _fixture.CreateClient();

        for (var attempt = 0; attempt < 4; attempt++)
        {
            var failed = await client.PostAsync("/api/auth/login",
                TestHelpers.Json(new { username, password = "wrong-password" }));

            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        // The fifth failed attempt is the one that trips the lockout.
        var fifth = await client.PostAsync("/api/auth/login",
            TestHelpers.Json(new { username, password = "wrong-password" }));
        Assert.Equal(HttpStatusCode.TooManyRequests, fifth.StatusCode);

        // Even the correct password must not succeed while the account is locked.
        var locked = await client.PostAsync("/api/auth/login",
            TestHelpers.Json(new { username, password = TestHelpers.Password }));

        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
        Assert.NotNull(locked.Headers.RetryAfter);
        Assert.NotNull(locked.Headers.RetryAfter.Delta);
        Assert.InRange(locked.Headers.RetryAfter.Delta.Value.TotalSeconds, 290, 300);

        using var document = JsonDocument.Parse(await locked.Content.ReadAsStringAsync());
        Assert.Equal(429, document.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("Account temporarily locked", document.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Successful_login_resets_access_failed_count()
    {
        var username = $"reset-{Guid.NewGuid():N}";
        await CreateUserAsync(username);

        var client = _fixture.CreateClient();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var failed = await client.PostAsync("/api/auth/login",
                TestHelpers.Json(new { username, password = "wrong-password" }));

            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        Assert.Equal(2, await GetAccessFailedCountAsync(username));

        var success = await client.PostAsync("/api/auth/login",
            TestHelpers.Json(new { username, password = TestHelpers.Password }));

        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        Assert.Equal(0, await GetAccessFailedCountAsync(username));
    }

    [Fact]
    public async Task Invalid_credentials_response_does_not_reveal_whether_the_user_exists()
    {
        var knownUser = $"known-{Guid.NewGuid():N}";
        await CreateUserAsync(knownUser);

        var client = _fixture.CreateClient();

        var unknownUser = await client.PostAsync("/api/auth/login",
            TestHelpers.Json(new { username = $"unknown-{Guid.NewGuid():N}", password = "wrong-password" }));
        var known = await client.PostAsync("/api/auth/login",
            TestHelpers.Json(new { username = knownUser, password = "wrong-password" }));

        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);
        Assert.Equal(unknownUser.StatusCode, known.StatusCode);

        using var unknownDocument = JsonDocument.Parse(await unknownUser.Content.ReadAsStringAsync());
        using var knownDocument = JsonDocument.Parse(await known.Content.ReadAsStringAsync());

        Assert.Equal("Invalid credentials", unknownDocument.RootElement.GetProperty("title").GetString());
        Assert.Equal(unknownDocument.RootElement.GetProperty("status").GetInt32(),
            knownDocument.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(unknownDocument.RootElement.GetProperty("title").GetString(),
            knownDocument.RootElement.GetProperty("title").GetString());
        Assert.Equal(unknownDocument.RootElement.GetProperty("detail").GetString(),
            knownDocument.RootElement.GetProperty("detail").GetString());
    }

    private async Task CreateUserAsync(string username)
    {
        using var scope = _fixture.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var result = await userManager.CreateAsync(
            new ApplicationUser { UserName = username, Email = $"{username}@localhost" },
            TestHelpers.Password);

        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));
    }

    private async Task<int> GetAccessFailedCountAsync(string username)
    {
        using var scope = _fixture.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = await userManager.FindByNameAsync(username);
        Assert.NotNull(user);

        return await userManager.GetAccessFailedCountAsync(user);
    }
}
