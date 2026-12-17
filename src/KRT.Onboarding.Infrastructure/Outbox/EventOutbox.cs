using System.Text.Json;
using KRT.Onboarding.Domain.Common;
using KRT.Onboarding.Domain.Contracts;
using KRT.Onboarding.Infrastructure.Persistence;

namespace KRT.Onboarding.Infrastructure.Outbox;

/// <summary>
/// Adds the event to the current DbContext, so it is saved in the same transaction as the business change.
/// </summary>
internal sealed class EventOutbox(OnboardingDbContext dbContext) : IEventOutbox
{
    public void Enqueue(IntegrationEvent integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        var payload = JsonSerializer.Serialize(
            integrationEvent,
            integrationEvent.GetType(),
            OutboxJsonSerializer.Options);

        dbContext.OutboxMessages.Add(new OutboxMessage(
            integrationEvent.EventId,
            integrationEvent.EventType,
            payload,
            integrationEvent.OccurredAt));
    }
}
