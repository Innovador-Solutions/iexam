using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace iExam.Web.Security;

/// <summary>
/// Rate limiting for abuse-prone endpoints (docs/03 §security). The "login" policy throttles credential
/// attempts per client IP — a fixed window that blunts password / exam-credential brute force without
/// affecting legitimate sign-ins. Rejected requests get 429.
/// </summary>
public static class RateLimiting
{
    public const string LoginPolicy = "login";

    public static IServiceCollection AddIExamRateLimiter(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(LoginPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));
        });

        return services;
    }
}
