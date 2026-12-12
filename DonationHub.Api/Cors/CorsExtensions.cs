using DonationHub.Infrastructure.Options;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;

namespace DonationHub.Api.Cors;

internal static class CorsExtensions
{
    public const string PolicyName = "frontend";

    public static IServiceCollection AddDonationHubCors(this IServiceCollection services)
    {
        services.AddCors();

        services.AddOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>()
            .Configure<IOptions<DonationHub.Infrastructure.Options.CorsOptions>>((cors, settings) =>
            {
                var s = settings.Value;

                cors.AddPolicy(PolicyName, policy =>
                {
                    policy.WithOrigins(s.AllowedOrigins)      
                          .WithMethods(s.AllowedMethods)      
                          .WithHeaders(s.AllowedHeaders)      
                          .WithExposedHeaders(s.ExposedHeaders)
                          .SetPreflightMaxAge(TimeSpan.FromSeconds(s.PreflightMaxAgeSeconds));

                    if (s.AllowCredentials)
                        policy.AllowCredentials();
                });
            });

        return services;
    }
}