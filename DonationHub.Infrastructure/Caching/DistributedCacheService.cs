using System.Text.Json;
using DonationHub.Application.Common.Caching;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace DonationHub.Infrastructure.Caching;

internal sealed class DistributedCacheService(IDistributedCache cache, ILogger<DistributedCacheService> logger)
    : ICacheService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly DistributedCacheEntryOptions GenerationOptions =
        new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24) };

    public async Task<T?> GetOrCreateAsync<T>(
        string group, string key, CachePolicy policy,
        Func<CancellationToken, Task<T?>> factory, CancellationToken ct) where T : class
    {
        string? fullKey = null;

        try
        {
            fullKey = $"{group}:{await GenerationAsync(group, ct)}:{key}";

            var bytes = await cache.GetAsync(fullKey, ct);
            if (bytes is not null)
                return JsonSerializer.Deserialize<T>(bytes, Json);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cache read failed for {Group}/{Key}; falling back to the database.", group, key);
        }

        var value = await factory(ct);   

        if (value is not null && fullKey is not null)
        {
            try
            {
                await cache.SetAsync(fullKey, JsonSerializer.SerializeToUtf8Bytes(value, Json),
                    new DistributedCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = policy.Absolute,
                        SlidingExpiration = policy.Sliding
                    }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Cache write failed for {Group}/{Key}.", group, key);
            }
        }

        return value;
    }

    public async Task InvalidateAsync(string group, CancellationToken ct = default)
    {
        try
        {
            await cache.SetStringAsync(GenerationKey(group), Guid.NewGuid().ToString("N"), GenerationOptions, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Cache invalidation failed for group {Group}; stale data may live until TTL.", group);
        }
    }

    private async Task<string> GenerationAsync(string group, CancellationToken ct)
    {
        var key = GenerationKey(group);
        var generation = await cache.GetStringAsync(key, ct);

        if (generation is null)
        {
            generation = Guid.NewGuid().ToString("N");
            await cache.SetStringAsync(key, generation, GenerationOptions, ct);
        }

        return generation;
    }

    private static string GenerationKey(string group) => $"gen:{group}";
}