namespace KRT.Onboarding.Domain.Common;

/// <summary>
/// Raised by the persistence layer when a unique constraint is violated by a concurrent write
/// that the business validation could not anticipate.
/// </summary>
public sealed class DuplicateKeyException : Exception
{
    public DuplicateKeyException()
    {
    }

    public DuplicateKeyException(string message)
        : base(message)
    {
    }

    public DuplicateKeyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
