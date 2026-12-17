using KRT.Onboarding.Domain.Common;

namespace KRT.Onboarding.Domain.Accounts.Events;

/// <summary>
/// Snapshot of an account carried by every account event, so consumers do not need to query the API.
/// </summary>
public abstract record AccountEvent : IntegrationEvent
{
    protected AccountEvent(Account account, DateTimeOffset occurredAt)
        : base(occurredAt)
    {
        ArgumentNullException.ThrowIfNull(account);

        AccountId = account.Id;
        HolderName = account.HolderName;
        Cpf = account.Cpf;
        Status = account.Status;
    }

    public Guid AccountId { get; }

    public string HolderName { get; }

    public string Cpf { get; }

    public AccountStatus Status { get; }
}
