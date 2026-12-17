using Microsoft.Extensions.Options;

namespace KRT.Onboarding.Service.Caching;

/// <summary>
/// Keeps a cached account until the end of the current business day,
/// so an account already read today is not fetched from the database again.
/// </summary>
public sealed class CacheExpirationPolicy
{
    private readonly TimeProvider _timeProvider;
    private readonly TimeZoneInfo _timeZone;

    public CacheExpirationPolicy(TimeProvider timeProvider, IOptions<CacheSettings> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _timeProvider = timeProvider;
        _timeZone = TimeZoneInfo.FindSystemTimeZoneById(settings.Value.TimeZoneId);
    }

    public TimeSpan GetTimeToLiveUntilEndOfDay()
    {
        var now = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), _timeZone);
        var nextMidnight = now.Date.AddDays(1);
        var endOfDay = new DateTimeOffset(nextMidnight, _timeZone.GetUtcOffset(nextMidnight));

        return endOfDay - now;
    }
}
