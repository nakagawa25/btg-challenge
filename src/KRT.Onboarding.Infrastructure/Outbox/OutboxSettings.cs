namespace KRT.Onboarding.Infrastructure.Outbox;

public sealed class OutboxSettings
{
    public const string SectionName = "Outbox";

    /// <summary>Runs the publisher inside the API. Set to false when it moves to a dedicated Worker Service.</summary>
    public bool PublisherEnabled { get; init; } = true;

    public TimeSpan PollingInterval { get; init; } = TimeSpan.FromSeconds(5);

    public int BatchSize { get; init; } = 50;

    public int MaxAttempts { get; init; } = 5;

    public TimeSpan RetryInterval { get; init; } = TimeSpan.FromMinutes(15);
}
