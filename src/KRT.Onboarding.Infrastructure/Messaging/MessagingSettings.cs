namespace KRT.Onboarding.Infrastructure.Messaging;

public sealed class MessagingSettings
{
    public const string SectionName = "Messaging";

    /// <summary>SNS topic that fans out account events to one SQS queue per consumer area.</summary>
    public string AccountEventsTopicArn { get; init; } = string.Empty;
}
