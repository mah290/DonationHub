using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using DonationHub.Api.ExceptionHandling;
using DonationHub.Application.Common.Results;
using DonationHub.Infrastructure.Options;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace DonationHub.Api.RateLimiting;

internal static class RateLimitingExtensions
{
    public static IServiceCollection AddDonationHubRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(_ => { });

        services.AddOptions<RateLimiterOptions>()
            .Configure<IOptions<RateLimitOptions>>((limiter, limits) =>
            {
                var cfg = limits.Value;
                limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                {
                    if (http.GetEndpoint()?.Metadata.GetMetadata<DisableRateLimitingAttribute>() is not null)
                        return RateLimitPartition.GetNoLimiter("excluded");

                    return RateLimitPartition.GetFixedWindowLimiter($"ip:{ClientIp(http)}", _ => Window(cfg.Global));
                });

                limiter.AddPolicy(RateLimitPolicies.Auth, http =>
                    RateLimitPartition.GetFixedWindowLimiter($"ip:{ClientIp(http)}", _ => Window(cfg.Auth)));

                limiter.AddPolicy(RateLimitPolicies.Donations, http =>
                    RateLimitPartition.GetFixedWindowLimiter(UserOrIp(http), _ => Window(cfg.Donations)));

                limiter.OnRejected = WriteRejectionAsync;
            });

        return services;
    }

    private static FixedWindowRateLimiterOptions Window(RateLimitRule rule) => new()
    {
        PermitLimit = rule.PermitLimit,
        Window = TimeSpan.FromSeconds(rule.WindowSeconds),
        QueueLimit = 0,              
        AutoReplenishment = true
    };

    private static string ClientIp(HttpContext http) =>
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static string UserOrIp(HttpContext http) =>
        http.User.FindFirstValue("sub") is { } id ? $"user:{id}" : $"ip:{ClientIp(http)}";

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken ct)
    {
        var http = context.HttpContext;

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            http.Response.Headers.RetryAfter =
                Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

        var problem = ProblemFactory.Create(http, CommonErrors.RateLimited());   

        http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        http.Response.ContentType = "application/problem+json";
        await http.Response.WriteAsJsonAsync(problem, options: null, "application/problem+json", ct);
    }
}