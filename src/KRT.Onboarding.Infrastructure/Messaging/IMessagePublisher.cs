namespace KRT.Onboarding.Infrastructure.Messaging;

/// <summary>
/// Sends a message to the message broker. Keeps the outbox independent of the broker technology.
/// </summary>
internal interface IMessagePublisher
{
    Task PublishAsync(Guid messageId, string messageType, string body, CancellationToken cancellationToken);
}
