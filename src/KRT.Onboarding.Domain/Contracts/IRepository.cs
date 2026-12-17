using KRT.Onboarding.Domain.Common;

namespace KRT.Onboarding.Domain.Contracts;

/// <summary>
/// Basic data access operations shared by every entity.
/// Changes are only persisted when <see cref="IUnitOfWork.SaveChangesAsync"/> is called.
/// </summary>
public interface IRepository<TEntity>
    where TEntity : class, IEntity
{
    /// <summary>Loads a tracked entity, ready to be changed.</summary>
    Task<TEntity?> FindByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Loads a read-only entity, without change tracking.</summary>
    Task<TEntity?> GetByIdAsNoTrackingAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<TEntity>> ListAsync(int skip, int take, CancellationToken cancellationToken);

    Task<int> CountAsync(CancellationToken cancellationToken);

    Task AddAsync(TEntity entity, CancellationToken cancellationToken);

    void Remove(TEntity entity);
}
