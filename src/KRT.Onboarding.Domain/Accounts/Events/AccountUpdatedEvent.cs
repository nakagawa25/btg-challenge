namespace KRT.Onboarding.Domain.Accounts.Events;

public sealed record AccountUpdatedEvent : AccountEvent
{
    public AccountUpdatedEvent(Account account, DateTimeOffset occurredAt)
        : base(account, occurredAt)
    {
    }
}
