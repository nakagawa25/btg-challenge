namespace KRT.Onboarding.Tests;

internal static class TestData
{
    public const string ValidCpf = "52998224725";
    public const string FormattedValidCpf = "529.982.247-25";
    public const string HolderName = "Maria Silva";

    /// <summary>16/12/2026 12:00 in Sao Paulo (UTC-3).</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 16, 15, 0, 0, TimeSpan.Zero);
}
