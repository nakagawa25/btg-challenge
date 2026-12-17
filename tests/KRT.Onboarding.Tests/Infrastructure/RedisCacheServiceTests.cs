using KRT.Onboarding.Domain.Accounts;
using KRT.Onboarding.Infrastructure.Caching;
using KRT.Onboarding.Service.Accounts;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace KRT.Onboarding.Tests.Infrastructure;

public sealed class RedisCacheServiceTests
{
    private readonly RedisCacheService _cacheService =
        new(new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));

    [Fact]
    public async Task SetAsync_ThenGetAsync_ReturnsTheSameValue()
    {
        // Arrange
        var account = AccountResponse.FromAccount(new Account(TestData.HolderName, TestData.ValidCpf));

        // Act
        await _cacheService.SetAsync("key", account, TimeSpan.FromMinutes(1), CancellationToken.None);
        var cachedAccount = await _cacheService.GetAsync<AccountResponse>("key", CancellationToken.None);

        // Assert
        Assert.Equal(account, cachedAccount);
    }

    [Fact]
    public async Task RemoveAsync_DeletesTheValue()
    {
        // Arrange
        var account = AccountResponse.FromAccount(new Account(TestData.HolderName, TestData.ValidCpf));
        await _cacheService.SetAsync("key", account, TimeSpan.FromMinutes(1), CancellationToken.None);

        // Act
        await _cacheService.RemoveAsync("key", CancellationToken.None);

        // Assert
        Assert.Null(await _cacheService.GetAsync<AccountResponse>("key", CancellationToken.None));
    }
}
