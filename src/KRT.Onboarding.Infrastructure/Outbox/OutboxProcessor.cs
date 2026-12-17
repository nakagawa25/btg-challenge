using KRT.Onboarding.Infrastructure.Messaging;
using KRT.Onboarding.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace KRT.Onboarding.Infrastructure.Outbox;

/// <summary>
/// Publishes pending outbox messages. A failed message is retried after <see cref="OutboxSettings.RetryInterval"/>
/// and dead-lettered after <see cref="OutboxSettings.MaxAttempts"/> attempts.
/// </summary>
internal sealed partial class OutboxProcessor(
    OnboardingDbContext dbContext,
    IMessagePublisher messagePublisher,
    TimeProvider timeProvider,
    IOptions<OutboxSettings> settings,
    ILogger<OutboxProcessor> logger)
{
    private readonly OutboxSettings _settings = settings.Value;

    public async Task<int> ProcessPendingMessagesAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        // ponytail: every API instance polls the same table, so the same message can be published twice
        // when the API scales out. Consumers are idempotent; see docs/fase2 (FOR UPDATE SKIP LOCKED).
        var messages = await dbContext.OutboxMessages
            .Where(message => message.ProcessedAt == null
                && message.DeadLetteredAt == null
                && (message.NextAttemptAt == null || message.NextAttemptAt <= now))
            .OrderBy(message => message.OccurredAt)
            .Take(_settings.BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            await PublishAsync(message, cancellationToken);

            // Saved per message, so a crash in the middle of a batch does not republish what was already sent.
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return messages.Count;
    }

    private async Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        try
        {
            await messagePublisher.PublishAsync(message.Id, message.EventType, message.Payload, cancellationToken);
            message.MarkAsProcessed(timeProvider.GetUtcNow());
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            message.RegisterFailure(exception.Message, timeProvider.GetUtcNow(), _settings);

            if (message.DeadLetteredAt is not null)
            {
                LogMessageDeadLettered(logger, exception, message.Id, message.EventType, message.Attempts);
            }
            else
            {
                LogPublishFailed(logger, exception, message.Id, message.EventType, message.Attempts, message.NextAttemptAt);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to publish outbox message {MessageId} ({EventType}). Attempt {Attempts}, next attempt at {NextAttemptAt}.")]
    private static partial void LogPublishFailed(ILogger logger, Exception exception, Guid messageId, string eventType, int attempts, DateTimeOffset? nextAttemptAt);

    [LoggerMessage(Level = LogLevel.Critical, Message = "Outbox message {MessageId} ({EventType}) was dead-lettered after {Attempts} attempts.")]
    private static partial void LogMessageDeadLettered(ILogger logger, Exception exception, Guid messageId, string eventType, int attempts);
}
