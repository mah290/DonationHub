using DonationHub.Application.Common.Results;

namespace DonationHub.Application.Common.Caching;

public static class CacheExtensions
{
    public static async Task<Result<T>> GetOrCreateResultAsync<T>(
        this ICacheService cache, string group, string key, CachePolicy policy,
        Func<CancellationToken, Task<Result<T>>> factory, CancellationToken ct) where T : class
    {
        Result<T>? failure = null;

        var value = await cache.GetOrCreateAsync<T>(group, key, policy, async token =>
        {
            var result = await factory(token);
            if (result.IsFailure)
            {
                failure = result;   
                return null;
            }
            return result.Value;
        }, ct);

        return failure ?? Result<T>.Success(value!);
    }
}