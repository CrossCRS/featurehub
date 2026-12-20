using System.Net;
using System.Reflection;
using System.Threading.RateLimiting;
using FeatureHub.Api.Controllers;
using FeatureHub.Api.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace FeatureHub.Api.Tests;

public class AuthRateLimitPolicyTests
{
    private static readonly IPAddress ClientIp = IPAddress.Parse("203.0.113.10");

    [Fact]
    public async Task Policy_rejects_requests_after_permit_limit_and_sets_retry_after()
    {
        var policy = new AuthRateLimitPolicy(new AuthRateLimitOptions { PermitLimit = 2, WindowMinutes = 1 });
        var limiter = PartitionedRateLimiter.Create<HttpContext, string>(policy.GetPartition);

        var context = CreateContext(ClientIp);
        Assert.True(limiter.AttemptAcquire(context).IsAcquired);
        Assert.True(limiter.AttemptAcquire(context).IsAcquired);

        var rejected = limiter.AttemptAcquire(context);
        Assert.False(rejected.IsAcquired);

        await policy.OnRejected(new OnRejectedContext { HttpContext = context, Lease = rejected }, CancellationToken.None);

        Assert.Equal(StatusCodes.Status429TooManyRequests, context.Response.StatusCode);
        Assert.True(context.Response.Headers.RetryAfter.Count > 0);
    }

    [Fact]
    public void Policy_partitions_by_client_ip_only()
    {
        var policy = new AuthRateLimitPolicy(new AuthRateLimitOptions { PermitLimit = 1, WindowMinutes = 1 });
        var limiter = PartitionedRateLimiter.Create<HttpContext, string>(policy.GetPartition);

        Assert.True(limiter.AttemptAcquire(CreateContext(ClientIp)).IsAcquired);
        Assert.False(limiter.AttemptAcquire(CreateContext(ClientIp)).IsAcquired);
        Assert.True(limiter.AttemptAcquire(CreateContext(IPAddress.Parse("203.0.113.11"))).IsAcquired);
    }

    [Theory]
    [InlineData(nameof(AuthController.Login), AuthRateLimiting.LoginPolicy)]
    [InlineData(nameof(AuthController.RefreshToken), AuthRateLimiting.RefreshPolicy)]
    public void Auth_endpoints_use_the_rate_limit_policies(string action, string policyName)
    {
        var method = typeof(AuthController).GetMethod(action);
        var attribute = method?.GetCustomAttribute<EnableRateLimitingAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal(policyName, attribute.PolicyName);
    }

    private static DefaultHttpContext CreateContext(IPAddress ip)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = ip;
        return context;
    }
}
