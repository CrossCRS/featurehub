using FeatureHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FeatureHub.Api.Tests;

[Collection(ApiCollection.Name)]
public class SeedingTests
{
    private readonly ApiFixture _fixture;

    public SeedingTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Application_start_in_development_seeds_the_database()
    {
        _fixture.CreateClient();

        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Assert.Equal(3, await db.Roles.CountAsync());
        Assert.Equal(3, await db.Users.CountAsync());
        Assert.Equal(3, await db.Projects.CountAsync());
        Assert.Equal(1, await db.Environments.CountAsync());
        Assert.Equal(3, await db.FeatureFlags.CountAsync());
        Assert.Contains(await db.Environments.Select(e => e.Token).ToListAsync(),
            token => token == ApiFixture.DemoToken);
    }
}
