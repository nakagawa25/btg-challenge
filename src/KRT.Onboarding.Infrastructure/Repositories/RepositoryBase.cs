using KRT.Onboarding.Domain.Common;
using KRT.Onboarding.Domain.Contracts;
using KRT.Onboarding.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KRT.Onboarding.Infrastructure.Repositories;

internal abstract class RepositoryBase<TEntity>(OnboardingDbContext dbContext) : IRepository<TEntity>
    where TEntity : class, IEntity
{
    protected DbSet<TEntity> DbSet { get; } = dbContext.Set<TEntity>();

    public async Task<TEntity?> FindByIdAsync(Guid id, CancellationToken cancellationToken) =>
        await DbSet.FindAsync([id], cancellationToken);

    public Task<TEntity?> GetByIdAsNoTrackingAsync(Guid id, CancellationToken cancellationToken) =>
        DbSet.AsNoTracking().FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);

    public async Task<IReadOnlyList<TEntity>> ListAsync(int skip, int take, CancellationToken cancellationToken) =>
        await DbSet.AsNoTracking()
            .OrderBy(entity => entity.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

    public Task<int> CountAsync(CancellationToken cancellationToken) =>
        DbSet.CountAsync(cancellationToken);

    public async Task AddAsync(TEntity entity, CancellationToken cancellationToken) =>
        await DbSet.AddAsync(entity, cancellationToken);

    public void Remove(TEntity entity) => DbSet.Remove(entity);
}
