using KRT.Onboarding.Domain.Common;

namespace KRT.Onboarding.Domain.Accounts;

/// <summary>
/// A customer account. The CPF identifies the holder and cannot change after the account is opened.
/// </summary>
public sealed class Account : BaseEntity
{
    public Account(string holderName, string cpf)
    {
        HolderName = holderName;
        Cpf = cpf;
        Status = AccountStatus.Active;
    }

    // Required by Entity Framework.
    private Account()
    {
        HolderName = string.Empty;
        Cpf = string.Empty;
    }

    public string HolderName { get; private set; }

    public string Cpf { get; private set; }

    public AccountStatus Status { get; private set; }

    public void Update(string holderName, AccountStatus status)
    {
        HolderName = holderName;
        Status = status;
    }
}
