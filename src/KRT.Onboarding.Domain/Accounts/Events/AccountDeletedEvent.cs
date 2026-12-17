namespace KRT.Onboarding.Domain.Accounts.Events;

public sealed record AccountDeletedEvent : AccountEvent
{
    public AccountDeletedEvent(Account account, DateTimeOffset occurredAt)
        : base(account, occurredAt)
    {
    }
}
