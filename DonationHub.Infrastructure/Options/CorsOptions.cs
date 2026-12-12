using System.ComponentModel.DataAnnotations;

namespace DonationHub.Infrastructure.Options;

public sealed class CorsOptions : IValidatableObject
{
    public const string SectionName = "Cors";

    public string[] AllowedOrigins { get; set; } = [];

    public string[] AllowedMethods { get; set; } = ["GET", "POST", "PUT", "DELETE", "OPTIONS"];

    public string[] AllowedHeaders { get; set; } =
        ["Authorization", "Content-Type", "Accept", "Accept-Language", "Idempotency-Key"];

    public string[] ExposedHeaders { get; set; } =
        ["Location", "Retry-After", "Content-Language", "api-supported-versions"];

    public bool AllowCredentials { get; set; }

    [Range(0, 86400)]
    public int PreflightMaxAgeSeconds { get; set; } = 600;

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (AllowedOrigins is not { Length: > 0 })
            yield return new ValidationResult(
                "At least one allowed origin is required (wildcards are not supported).",
                [nameof(AllowedOrigins)]);

        foreach (var origin in AllowedOrigins ?? [])
        {
            if (origin.Trim() == "*" || origin.Contains('*'))
                yield return new ValidationResult(
                    $"Origin '{origin}': wildcards are not allowed. List the exact origins.",
                    [nameof(AllowedOrigins)]);
            else if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                     || uri.Scheme is not ("http" or "https")
                     || uri.PathAndQuery != "/"
                     || origin.EndsWith('/'))
                yield return new ValidationResult(
                    $"Origin '{origin}' must look like 'https://host[:port]' (no path, no trailing slash).",
                    [nameof(AllowedOrigins)]);
        }

        if (AllowedMethods is not { Length: > 0 })
            yield return new ValidationResult("At least one allowed method is required.", [nameof(AllowedMethods)]);

        if (AllowedHeaders is not { Length: > 0 })
            yield return new ValidationResult("At least one allowed header is required.", [nameof(AllowedHeaders)]);

        if (AllowedMethods.Concat(AllowedHeaders).Any(v => v.Trim() == "*"))
            yield return new ValidationResult(
                "Methods and headers must be listed explicitly (no '*').",
                [nameof(AllowedMethods), nameof(AllowedHeaders)]);
    }
}