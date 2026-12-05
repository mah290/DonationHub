namespace DonationHub.Application.Common.Caching;

public sealed record CachePolicy(TimeSpan Absolute, TimeSpan? Sliding = null);

public interface ICacheService
{
    Task<T?> GetOrCreateAsync<T>(
        string group, string key, CachePolicy policy,
        Func<CancellationToken, Task<T?>> factory, CancellationToken ct) where T : class;

    Task InvalidateAsync(string group, CancellationToken ct = default);
}