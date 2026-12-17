using KRT.Onboarding.Domain.Accounts;
using KRT.Onboarding.Domain.Contracts;
using KRT.Onboarding.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KRT.Onboarding.Infrastructure.Repositories;

internal sealed class AccountRepository(OnboardingDbContext dbContext)
    : RepositoryBase<Account>(dbContext), IAccountRepository
{
    public Task<bool> ExistsByCpfAsync(string cpf, CancellationToken cancellationToken) =>
        DbSet.AsNoTracking().AnyAsync(account => account.Cpf == cpf, cancellationToken);
}
