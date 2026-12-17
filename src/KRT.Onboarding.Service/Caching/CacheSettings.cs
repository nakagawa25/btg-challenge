namespace KRT.Onboarding.Service.Caching;

public sealed class CacheSettings
{
    public const string SectionName = "Cache";

    /// <summary>IANA time zone that defines when the business day ends.</summary>
    public string TimeZoneId { get; init; } = "America/Sao_Paulo";
}
