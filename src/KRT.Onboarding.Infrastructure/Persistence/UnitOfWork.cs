using KRT.Onboarding.Domain.Common;
using KRT.Onboarding.Domain.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KRT.Onboarding.Infrastructure.Persistence;

/// <summary>
/// A single SaveChanges call is a single database transaction, which keeps
/// the business change and its outbox message atomic.
/// </summary>
internal sealed class UnitOfWork(OnboardingDbContext dbContext) : IUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new DuplicateKeyException("A record with the same unique key already exists.", exception);
        }
    }
}
