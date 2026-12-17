namespace KRT.Onboarding.Domain.Common;

/// <summary>
/// Event published to other areas of the bank. <see cref="EventId"/> lets consumers discard duplicates.
/// </summary>
public abstract record IntegrationEvent
{
    protected IntegrationEvent(DateTimeOffset occurredAt)
    {
        EventId = Guid.NewGuid();
        OccurredAt = occurredAt;
    }

    public Guid EventId { get; }

    public DateTimeOffset OccurredAt { get; }

    public string EventType => GetType().Name;
}
