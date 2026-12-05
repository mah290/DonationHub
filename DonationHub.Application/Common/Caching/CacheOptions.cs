using System.ComponentModel.DataAnnotations;

namespace DonationHub.Application.Common.Caching;

public enum CacheProvider { Memory, Redis }

public sealed class CacheOptions : IValidatableObject
{
    public const string SectionName = "Cache";

    public CacheProvider Provider { get; set; } = CacheProvider.Memory;
    public string RedisConnectionString { get; set; } = string.Empty;
    public string InstanceName { get; set; } = "donationhub:";

    [Range(1, 1440)] public int CategoriesMinutes { get; set; } = 30;
    [Range(1, 3600)] public int ListSeconds { get; set; } = 60;
    [Range(1, 3600)] public int SuccessStoriesSeconds { get; set; } = 300;
    [Range(1, 3600)] public int DetailsSlidingSeconds { get; set; } = 120;
    [Range(1, 86400)] public int DetailsAbsoluteSeconds { get; set; } = 600;

    public CachePolicy CategoriesPolicy() => new(TimeSpan.FromMinutes(CategoriesMinutes));
    public CachePolicy ListPolicy() => new(TimeSpan.FromSeconds(ListSeconds));
    public CachePolicy SuccessStoriesPolicy() => new(TimeSpan.FromSeconds(SuccessStoriesSeconds));
    public CachePolicy DetailsPolicy() =>
        new(TimeSpan.FromSeconds(DetailsAbsoluteSeconds), TimeSpan.FromSeconds(DetailsSlidingSeconds));

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Provider == CacheProvider.Redis && string.IsNullOrWhiteSpace(RedisConnectionString))
            yield return new ValidationResult(
                "RedisConnectionString is required when Provider is Redis.", [nameof(RedisConnectionString)]);

        if (DetailsSlidingSeconds > DetailsAbsoluteSeconds)
            yield return new ValidationResult(
                "DetailsSlidingSeconds must not exceed DetailsAbsoluteSeconds.", [nameof(DetailsSlidingSeconds)]);
    }
}