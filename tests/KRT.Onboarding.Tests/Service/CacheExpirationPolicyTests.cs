using KRT.Onboarding.Service.Caching;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace KRT.Onboarding.Tests.Service;

public sealed class CacheExpirationPolicyTests
{
    [Theory]
    [InlineData("2026-12-16T15:00:00Z", 12 * 60 * 60)]  // 12:00 in Sao Paulo
    [InlineData("2026-12-17T02:59:59Z", 1)]            // 23:59:59 in Sao Paulo
    [InlineData("2026-12-17T03:00:00Z", 24 * 60 * 60)] // midnight in Sao Paulo
    public void GetTimeToLiveUntilEndOfDay_ReturnsTimeUntilLocalMidnight(string utcNow, int expectedSeconds)
    {
        // Arrange
        var timeProvider = new FakeTimeProvider(DateTimeOffset.Parse(utcNow, System.Globalization.CultureInfo.InvariantCulture));
        var policy = new CacheExpirationPolicy(timeProvider, Options.Create(new CacheSettings()));

        // Act
        var timeToLive = policy.GetTimeToLiveUntilEndOfDay();

        // Assert
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), timeToLive);
    }
}
