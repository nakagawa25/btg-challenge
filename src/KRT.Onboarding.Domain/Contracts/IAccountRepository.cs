using KRT.Onboarding.Domain.Accounts;

namespace KRT.Onboarding.Domain.Contracts;

public interface IAccountRepository : IRepository<Account>
{
    Task<bool> ExistsByCpfAsync(string cpf, CancellationToken cancellationToken);
}
