using KRT.Onboarding.Service.Validation;

namespace KRT.Onboarding.Tests.Service;

public sealed class CpfValidatorTests
{
    [Theory]
    [InlineData("52998224725")]
    [InlineData("529.982.247-25")]
    [InlineData("111.444.777-35")]
    public void IsValid_WithValidCpf_ReturnsTrue(string cpf)
    {
        // Act
        var isValid = CpfValidator.IsValid(cpf);

        // Assert
        Assert.True(isValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("11111111111")]
    [InlineData("52998224724")]
    [InlineData("5299822472a5")]
    [InlineData("529982247250")]
    public void IsValid_WithInvalidCpf_ReturnsFalse(string? cpf)
    {
        // Act
        var isValid = CpfValidator.IsValid(cpf);

        // Assert
        Assert.False(isValid);
    }

    [Fact]
    public void Normalize_WithFormattedCpf_KeepsOnlyDigits()
    {
        // Act
        var normalized = CpfValidator.Normalize(" 529.982.247-25 ");

        // Assert
        Assert.Equal("52998224725", normalized);
    }
}
