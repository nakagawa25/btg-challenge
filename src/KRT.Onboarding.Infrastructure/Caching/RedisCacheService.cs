using System.Text.Json;
using System.Text.Json.Serialization;
using KRT.Onboarding.Domain.Contracts;
using Microsoft.Extensions.Caching.Distributed;

namespace KRT.Onboarding.Infrastructure.Caching;

/// <summary>
/// Cache backed by Redis (Amazon ElastiCache in AWS), shared by every API instance.
/// </summary>
internal sealed class RedisCacheService(IDistributedCache distributedCache) : ICacheService
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<TValue?> GetAsync<TValue>(string key, CancellationToken cancellationToken)
        where TValue : class
    {
        var cachedValue = await distributedCache.GetAsync(key, cancellationToken);

        return cachedValue is null
            ? null
            : JsonSerializer.Deserialize<TValue>(cachedValue, SerializerOptions);
    }

    public Task SetAsync<TValue>(string key, TValue value, TimeSpan timeToLive, CancellationToken cancellationToken)
        where TValue : class
    {
        var options = new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = timeToLive };
        var serializedValue = JsonSerializer.SerializeToUtf8Bytes(value, SerializerOptions);

        return distributedCache.SetAsync(key, serializedValue, options, cancellationToken);
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken) =>
        distributedCache.RemoveAsync(key, cancellationToken);
}
