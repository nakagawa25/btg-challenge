using KRT.Onboarding.Domain.Accounts;

namespace KRT.Onboarding.Service.Accounts;

public sealed record AccountResponse(
    Guid Id,
    string HolderName,
    string Cpf,
    AccountStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt)
{
    public static AccountResponse FromAccount(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);

        return new AccountResponse(
            account.Id,
            account.HolderName,
            account.Cpf,
            account.Status,
            account.CreatedAt,
            account.UpdatedAt);
    }
}
