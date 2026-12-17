using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Microsoft.Extensions.Options;

namespace KRT.Onboarding.Infrastructure.Messaging;

/// <summary>
/// Publishes to Amazon SNS. Consumers subscribe their own SQS queue (with retry policy and DLQ)
/// and can filter by the EventType message attribute.
/// </summary>
internal sealed class SnsMessagePublisher(
    IAmazonSimpleNotificationService snsClient,
    IOptions<MessagingSettings> settings) : IMessagePublisher
{
    public const string EventIdAttribute = "EventId";
    public const string EventTypeAttribute = "EventType";

    public async Task PublishAsync(Guid messageId, string messageType, string body, CancellationToken cancellationToken)
    {
        var request = new PublishRequest
        {
            TopicArn = settings.Value.AccountEventsTopicArn,
            Message = body,
            MessageAttributes = new Dictionary<string, MessageAttributeValue>
            {
                [EventIdAttribute] = new() { DataType = "String", StringValue = messageId.ToString() },
                [EventTypeAttribute] = new() { DataType = "String", StringValue = messageType }
            }
        };

        await snsClient.PublishAsync(request, cancellationToken);
    }
}
