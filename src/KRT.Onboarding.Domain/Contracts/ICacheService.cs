namespace KRT.Onboarding.Domain.Contracts;

public interface ICacheService
{
    Task<TValue?> GetAsync<TValue>(string key, CancellationToken cancellationToken)
        where TValue : class;

    Task SetAsync<TValue>(string key, TValue value, TimeSpan timeToLive, CancellationToken cancellationToken)
        where TValue : class;

    Task RemoveAsync(string key, CancellationToken cancellationToken);
}
