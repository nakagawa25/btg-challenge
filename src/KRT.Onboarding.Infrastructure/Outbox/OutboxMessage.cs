namespace KRT.Onboarding.Infrastructure.Outbox;

/// <summary>
/// An integration event waiting to be published. Its id is the event id,
/// which consumers use to discard duplicates.
/// </summary>
public sealed class OutboxMessage
{
    public OutboxMessage(Guid id, string eventType, string payload, DateTimeOffset occurredAt)
    {
        Id = id;
        EventType = eventType;
        Payload = payload;
        OccurredAt = occurredAt;
    }

    public Guid Id { get; private set; }

    public string EventType { get; private set; }

    public string Payload { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset? NextAttemptAt { get; private set; }

    /// <summary>Set when every retry failed: the message stops being published and needs manual analysis.</summary>
    public DateTimeOffset? DeadLetteredAt { get; private set; }

    public string? LastError { get; private set; }

    public void MarkAsProcessed(DateTimeOffset processedAt)
    {
        ProcessedAt = processedAt;
        NextAttemptAt = null;
    }

    public void RegisterFailure(string error, DateTimeOffset failedAt, OutboxSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        Attempts++;
        LastError = error.Length > 2000 ? error[..2000] : error;

        if (Attempts >= settings.MaxAttempts)
        {
            DeadLetteredAt = failedAt;
            NextAttemptAt = null;
            return;
        }

        NextAttemptAt = failedAt + settings.RetryInterval;
    }
}
