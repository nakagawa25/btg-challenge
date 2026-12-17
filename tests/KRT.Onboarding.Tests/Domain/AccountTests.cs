using KRT.Onboarding.Domain.Accounts;

namespace KRT.Onboarding.Tests.Domain;

public sealed class AccountTests
{
    [Fact]
    public void Constructor_WithHolderAndCpf_CreatesActiveAccountWithId()
    {
        // Arrange & Act
        var account = new Account(TestData.HolderName, TestData.ValidCpf);

        // Assert
        Assert.NotEqual(Guid.Empty, account.Id);
        Assert.Equal(TestData.HolderName, account.HolderName);
        Assert.Equal(TestData.ValidCpf, account.Cpf);
        Assert.Equal(AccountStatus.Active, account.Status);
    }

    [Fact]
    public void Update_WithNewNameAndStatus_ChangesThemAndKeepsCpf()
    {
        // Arrange
        var account = new Account(TestData.HolderName, TestData.ValidCpf);

        // Act
        account.Update("Maria Souza", AccountStatus.Inactive);

        // Assert
        Assert.Equal("Maria Souza", account.HolderName);
        Assert.Equal(AccountStatus.Inactive, account.Status);
        Assert.Equal(TestData.ValidCpf, account.Cpf);
    }
}
