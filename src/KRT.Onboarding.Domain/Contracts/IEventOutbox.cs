using KRT.Onboarding.Domain.Common;

namespace KRT.Onboarding.Domain.Contracts;

/// <summary>
/// Outbox Pattern: stores an event in the same transaction as the business change.
/// A background publisher delivers it to the message broker afterwards.
/// </summary>
public interface IEventOutbox
{
    void Enqueue(IntegrationEvent integrationEvent);
}
