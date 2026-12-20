using System.Net;

namespace FeatureHub.Api.Tests;

[Collection(ApiCollection.Name)]
public class PublicFeatureFlagTests
{
    private readonly ApiFixture _fixture;

    public PublicFeatureFlagTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Seeded_token_returns_only_active_flags_with_data()
    {
        var client = _fixture.CreateClient();

        var response = await client.GetAsync($"/api/public/{ApiFixture.DemoToken}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        
        Assert.Contains("demo_feature_flag_1", body);
        Assert.Contains("demo_feature_flag_3", body);
        Assert.Contains("some data here", body);
        // Inactive/false flag must be excluded entirely.
        Assert.DoesNotContain("demo_feature_flag_2", body);
    }

    [Fact]
    public async Task Unknown_environment_token_returns_not_found()
    {
        var client = _fixture.CreateClient();

        var response = await client.GetAsync($"/api/public/{Guid.NewGuid():N}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
