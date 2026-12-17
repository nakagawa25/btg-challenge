namespace KRT.Onboarding.Domain.Common;

/// <summary>
/// Base class holding the properties common to every entity.
/// Audit timestamps are filled by the persistence layer when changes are saved.
/// </summary>
public abstract class BaseEntity : IEntity
{
    protected BaseEntity()
    {
        Id = Guid.NewGuid();
    }

    public Guid Id { get; protected set; }

    public DateTimeOffset CreatedAt { get; protected set; }

    public DateTimeOffset? UpdatedAt { get; protected set; }
}
