using DonationHub.Application.Common.Caching;
using Microsoft.Extensions.Caching.Memory;

namespace DonationHub.Infrastructure.Caching;

internal sealed class MemoryCacheService(IMemoryCache memory) : ICacheService
{
    private static readonly TimeSpan GenerationLifetime = TimeSpan.FromHours(24);

    public async Task<T?> GetOrCreateAsync<T>(
        string group, string key, CachePolicy policy,
        Func<CancellationToken, Task<T?>> factory, CancellationToken ct) where T : class
    {
        var fullKey = $"{group}:{Generation(group)}:{key}";

        if (memory.TryGetValue(fullKey, out T? cached) && cached is not null)
            return cached;

        var value = await factory(ct);

        if (value is not null)
            memory.Set(fullKey, value, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = policy.Absolute,
                SlidingExpiration = policy.Sliding
            });

        return value;
    }

    public Task InvalidateAsync(string group, CancellationToken ct = default)
    {
        memory.Set(GenerationKey(group), NewGeneration(),
            new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = GenerationLifetime });
        return Task.CompletedTask;
    }

    private string Generation(string group) =>
        memory.GetOrCreate(GenerationKey(group), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = GenerationLifetime;
            return NewGeneration();
        })!;

    private static string GenerationKey(string group) => $"gen:{group}";
    private static string NewGeneration() => Guid.NewGuid().ToString("N");
}