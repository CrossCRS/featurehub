using FeatureHub.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace FeatureHub.Api.Tests;

public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string DemoEnvironmentToken = "123e4567e89b12d3a456426614174000";
    private const string SecretKey = "featurehub-integration-tests-secret-key-0123456789";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16")
        .WithDatabase("FeatureHub")
        .WithUsername("postgres")
        .WithPassword("FeatureHubTests2026")
        .Build();

    private string? _previousConnectionString;
    private string? _previousSecretKey;
    private string? _previousLoginPermitLimit;

    public string ConnectionString => _postgres.GetConnectionString();

    public static string DemoToken => DemoEnvironmentToken;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        await using var db = new ApplicationDbContext(options);
        await db.Database.MigrateAsync();

        // Environment variables are read by WebApplication.CreateBuilder before services
        // are registered, so the key used by JWT auth and by login is identical.
        _previousConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        _previousSecretKey = Environment.GetEnvironmentVariable("JwtSettings__SecretKey");
        _previousLoginPermitLimit = Environment.GetEnvironmentVariable("RateLimiting__Login__PermitLimit");
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", ConnectionString);
        Environment.SetEnvironmentVariable("JwtSettings__SecretKey", SecretKey);
        // Integration tests share one IP through TestServer; raise the fixed-window limit
        // so repeated test runs within five minutes do not trip the production default.
        Environment.SetEnvironmentVariable("RateLimiting__Login__PermitLimit", "200");
    }

    public override async ValueTask DisposeAsync()
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", _previousConnectionString);
        Environment.SetEnvironmentVariable("JwtSettings__SecretKey", _previousSecretKey);
        Environment.SetEnvironmentVariable("RateLimiting__Login__PermitLimit", _previousLoginPermitLimit);
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
    }
}
