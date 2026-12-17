using KRT.Onboarding.Domain.Common;

namespace KRT.Onboarding.Tests.Domain;

public sealed class ResultTests
{
    private static readonly Error SampleError = Error.Validation("Sample.Code", "Sample message.");

    [Fact]
    public void Success_WithValue_ExposesValue()
    {
        // Arrange & Act
        var result = Result.Success(42);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
        Assert.Equal(Error.None, result.Error);
    }

    [Fact]
    public void Failure_WhenValueIsAccessed_Throws()
    {
        // Arrange
        var result = Result.Failure<int>(SampleError);

        // Act & Assert
        Assert.True(result.IsFailure);
        Assert.Equal(SampleError, result.Error);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Failure_WithoutError_Throws()
    {
        // Act & Assert
        Assert.Throws<ArgumentException>(() => Result.Failure(Error.None));
    }
}
