using System.ComponentModel.DataAnnotations;

namespace DonationHub.Infrastructure.Options;

public sealed class RateLimitRule
{
    public int PermitLimit { get; set; }
    public int WindowSeconds { get; set; } = 60;
}

public sealed class RateLimitOptions : IValidatableObject
{
    public const string SectionName = "RateLimit";

    public RateLimitRule Global { get; set; } = new() { PermitLimit = 100 };      // for each IP
    public RateLimitRule Auth { get; set; } = new() { PermitLimit = 10 };         // login, register, refresh for each IP
    public RateLimitRule Donations { get; set; } = new() { PermitLimit = 20 };    // for each user, per minute

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        foreach (var (name, rule) in new[] { (nameof(Global), Global), (nameof(Auth), Auth), (nameof(Donations), Donations) })
        {
            if (rule.PermitLimit < 1)
                yield return new ValidationResult(
                    $"{name}:PermitLimit must be at least 1.", [$"{name}.{nameof(rule.PermitLimit)}"]);

            if (rule.WindowSeconds is < 1 or > 3600)
                yield return new ValidationResult(
                    $"{name}:WindowSeconds must be between 1 and 3600.", [$"{name}.{nameof(rule.WindowSeconds)}"]);
        }
    }
}