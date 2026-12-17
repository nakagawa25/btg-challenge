namespace KRT.Onboarding.Service.Caching;

public static class AccountCacheKeys
{
    public static string ById(Guid accountId) => $"accounts:{accountId}";
}
