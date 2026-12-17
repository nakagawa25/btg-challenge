namespace KRT.Onboarding.Domain.Contracts;

/// <summary>
/// Persists every pending change (entities and outbox messages) in a single transaction.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
