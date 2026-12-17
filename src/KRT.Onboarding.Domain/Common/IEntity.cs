namespace KRT.Onboarding.Domain.Common;

/// <summary>
/// Contract shared by every persistent entity of the domain.
/// </summary>
public interface IEntity
{
    Guid Id { get; }
}
