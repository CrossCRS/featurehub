using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace FeatureHub.Api.Infrastructure;

internal sealed class AuthRateLimitOptions
{
    public int PermitLimit { get; set; } = 20;
    public int WindowMinutes { get; set; } = 5;
}

internal static class AuthRateLimiting
{
    public const string LoginPolicy = "auth-login";
    public const string RefreshPolicy = "auth-refresh";

    public static string IpPartitionKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}

internal sealed class AuthRateLimitPolicy : IRateLimiterPolicy<string>
{
    private readonly AuthRateLimitOptions _options;

    public AuthRateLimitPolicy(AuthRateLimitOptions options)
    {
        _options = options;

        OnRejected = (context, _) =>
        {
            context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            {
                context.HttpContext.Response.Headers.RetryAfter =
                    ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
            }

            return ValueTask.CompletedTask;
        };
    }

    public Func<OnRejectedContext, CancellationToken, ValueTask> OnRejected { get; }

    public RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
        RateLimitPartition.GetFixedWindowLimiter(
            AuthRateLimiting.IpPartitionKey(httpContext),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = _options.PermitLimit,
                Window = TimeSpan.FromMinutes(_options.WindowMinutes),
                QueueLimit = 0,
                AutoReplenishment = true
            });
}
