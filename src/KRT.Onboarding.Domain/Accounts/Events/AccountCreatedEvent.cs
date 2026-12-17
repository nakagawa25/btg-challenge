namespace KRT.Onboarding.Domain.Accounts.Events;

public sealed record AccountCreatedEvent : AccountEvent
{
    public AccountCreatedEvent(Account account, DateTimeOffset occurredAt)
        : base(account, occurredAt)
    {
    }
}
