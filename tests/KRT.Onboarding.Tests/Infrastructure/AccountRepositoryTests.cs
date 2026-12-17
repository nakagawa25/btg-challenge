using KRT.Onboarding.Domain.Accounts;
using KRT.Onboarding.Infrastructure.Persistence;
using KRT.Onboarding.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace KRT.Onboarding.Tests.Infrastructure;

public sealed class AccountRepositoryTests : IDisposable
{
    private readonly FakeTimeProvider _timeProvider = new(TestData.Now);
    private readonly OnboardingDbContext _dbContext;
    private readonly AccountRepository _accountRepository;

    public AccountRepositoryTests()
    {
        _dbContext = InMemoryDbContextFactory.Create(_timeProvider);
        _accountRepository = new AccountRepository(_dbContext);
    }

    public void Dispose() => _dbContext.Dispose();

    [Fact]
    public async Task AddAsync_WhenSaved_SetsCreatedAt()
    {
        // Arrange
        var account = new Account(TestData.HolderName, TestData.ValidCpf);

        // Act
        await _accountRepository.AddAsync(account, CancellationToken.None);
        await _dbContext.SaveChangesAsync();

        // Assert
        Assert.Equal(TestData.Now, account.CreatedAt);
        Assert.Null(account.UpdatedAt);
    }

    [Fact]
    public async Task SaveChanges_WhenAccountIsModified_SetsUpdatedAt()
    {
        // Arrange
        var account = await AddAccountAsync(TestData.ValidCpf);
        _timeProvider.Advance(TimeSpan.FromHours(1));

        // Act
        account.Update("Maria Souza", AccountStatus.Inactive);
        await _dbContext.SaveChangesAsync();

        // Assert
        Assert.Equal(TestData.Now.AddHours(1), account.UpdatedAt);
    }

    [Fact]
    public async Task ExistsByCpfAsync_ReturnsWhetherTheCpfIsRegistered()
    {
        // Arrange
        await AddAccountAsync(TestData.ValidCpf);

        // Act & Assert
        Assert.True(await _accountRepository.ExistsByCpfAsync(TestData.ValidCpf, CancellationToken.None));
        Assert.False(await _accountRepository.ExistsByCpfAsync("11144477735", CancellationToken.None));
    }

    [Fact]
    public async Task GetByIdAsNoTrackingAsync_ReturnsAnUntrackedAccount()
    {
        // Arrange
        var account = await AddAccountAsync(TestData.ValidCpf);
        _dbContext.ChangeTracker.Clear();

        // Act
        var loadedAccount = await _accountRepository.GetByIdAsNoTrackingAsync(account.Id, CancellationToken.None);

        // Assert
        Assert.NotNull(loadedAccount);
        Assert.Equal(EntityState.Detached, _dbContext.Entry(loadedAccount).State);
    }

    [Fact]
    public async Task ListAsync_ReturnsTheRequestedPage()
    {
        // Arrange
        await AddAccountAsync(TestData.ValidCpf);
        await AddAccountAsync("11144477735");

        // Act
        var page = await _accountRepository.ListAsync(1, 10, CancellationToken.None);
        var total = await _accountRepository.CountAsync(CancellationToken.None);

        // Assert
        Assert.Single(page);
        Assert.Equal(2, total);
    }

    [Fact]
    public async Task Remove_WhenSaved_DeletesTheAccount()
    {
        // Arrange
        var account = await AddAccountAsync(TestData.ValidCpf);

        // Act
        _accountRepository.Remove(account);
        await _dbContext.SaveChangesAsync();

        // Assert
        Assert.Null(await _accountRepository.FindByIdAsync(account.Id, CancellationToken.None));
    }

    private async Task<Account> AddAccountAsync(string cpf)
    {
        var account = new Account(TestData.HolderName, cpf);
        await _accountRepository.AddAsync(account, CancellationToken.None);
        await _dbContext.SaveChangesAsync();
        return account;
    }
}
