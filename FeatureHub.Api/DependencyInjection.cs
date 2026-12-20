using FeatureHub.Api.Infrastructure;
using FeatureHub.Api.Infrastructure.OpenApi;

namespace FeatureHub.Api;

public static class DependencyInjection
{
    public static void AddApiServices(this IHostApplicationBuilder builder)
    {
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<AppExceptionHandler>();

        var loginLimits = builder.Configuration.GetSection("RateLimiting:Login").Get<AuthRateLimitOptions>() ?? new();
        var refreshLimits = builder.Configuration.GetSection("RateLimiting:Refresh").Get<AuthRateLimitOptions>() ?? new();

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthRateLimiting.LoginPolicy, new AuthRateLimitPolicy(loginLimits));
            options.AddPolicy(AuthRateLimiting.RefreshPolicy, new AuthRateLimitPolicy(refreshLimits));
        });

        builder.Services.AddControllers();
        builder.Services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
        });

        builder.Services.AddCors(options =>
        {
            options.AddDefaultPolicy(policy =>
            {
                policy.AllowAnyOrigin()
                      .AllowAnyMethod()
                      .AllowAnyHeader();
            });
        });
    }
}
