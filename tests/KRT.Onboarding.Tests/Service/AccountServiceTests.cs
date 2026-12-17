using KRT.Onboarding.Domain.Accounts;
using KRT.Onboarding.Domain.Accounts.Events;
using KRT.Onboarding.Domain.Common;
using KRT.Onboarding.Domain.Contracts;
using KRT.Onboarding.Service.Accounts;
using KRT.Onboarding.Service.Caching;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace KRT.Onboarding.Tests.Service;

public sealed class AccountServiceTests
{
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IEventOutbox _eventOutbox = Substitute.For<IEventOutbox>();
    private readonly ICacheService _cacheService = Substitute.For<ICacheService>();
    private readonly FakeTimeProvider _timeProvider = new(TestData.Now);
    private readonly AccountService _accountService;

    public AccountServiceTests()
    {
        var cacheExpirationPolicy = new CacheExpirationPolicy(_timeProvider, Options.Create(new CacheSettings()));

        _accountService = new AccountService(
            _accountRepository,
            _unitOfWork,
            _eventOutbox,
            _cacheService,
            cacheExpirationPolicy,
            _timeProvider);
    }

    [Fact]
    public async Task Create_WithValidRequest_PersistsAccountAndEnqueuesCreatedEvent()
    {
        // Arrange
        var request = new CreateAccountRequest(TestData.HolderName, TestData.ValidCpf);

        // Act
        var result = await _accountService.CreateAsync(request, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(AccountStatus.Active, result.Value.Status);
        await _accountRepository.Received(1).AddAsync(Arg.Is<Account>(account => account.Cpf == TestData.ValidCpf), Arg.Any<CancellationToken>());
        _eventOutbox.Received(1).Enqueue(Arg.Is<AccountCreatedEvent>(@event => @event.AccountId == result.Value.Id && @event.OccurredAt == TestData.Now));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_WithFormattedCpf_StoresOnlyDigits()
    {
        // Arrange
        var request = new CreateAccountRequest($"  {TestData.HolderName}  ", TestData.FormattedValidCpf);

        // Act
        var result = await _accountService.CreateAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal(TestData.ValidCpf, result.Value.Cpf);
        Assert.Equal(TestData.HolderName, result.Value.HolderName);
    }

    [Theory]
    [InlineData(TestData.HolderName, "12345678900", "Account.InvalidCpf")]
    [InlineData("Al", TestData.ValidCpf, "Account.InvalidHolderName")]
    [InlineData("   ", TestData.ValidCpf, "Account.InvalidHolderName")]
    public async Task Create_WithInvalidData_ReturnsValidationErrorAndPersistsNothing(string holderName, string cpf, string expectedErrorCode)
    {
        // Arrange
        var request = new CreateAccountRequest(holderName, cpf);

        // Act
        var result = await _accountService.CreateAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(expectedErrorCode, result.Error.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        _eventOutbox.DidNotReceive().Enqueue(Arg.Any<IntegrationEvent>());
    }

    [Fact]
    public async Task Create_WithRegisteredCpf_ReturnsConflict()
    {
        // Arrange
        _accountRepository.ExistsByCpfAsync(TestData.ValidCpf, Arg.Any<CancellationToken>()).Returns(true);
        var request = new CreateAccountRequest(TestData.HolderName, TestData.FormattedValidCpf);

        // Act
        var result = await _accountService.CreateAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal(AccountErrors.CpfAlreadyRegistered, result.Error);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetById_WhenAccountIsCached_ReturnsItWithoutQueryingDatabase()
    {
        // Arrange
        var account = new Account(TestData.HolderName, TestData.ValidCpf);
        var cachedAccount = AccountResponse.FromAccount(account);
        _cacheService.GetAsync<AccountResponse>(AccountCacheKeys.ById(account.Id), Arg.Any<CancellationToken>()).Returns(cachedAccount);

        // Act
        var result = await _accountService.GetByIdAsync(account.Id, CancellationToken.None);

        // Assert
        Assert.Equal(cachedAccount, result.Value);
        await _accountRepository.DidNotReceive().GetByIdAsNoTrackingAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetById_WhenAccountIsNotCached_QueriesDatabaseAndCachesUntilEndOfDay()
    {
        // Arrange
        var account = new Account(TestData.HolderName, TestData.ValidCpf);
        _accountRepository.GetByIdAsNoTrackingAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);

        // Act
        var result = await _accountService.GetByIdAsync(account.Id, CancellationToken.None);

        // Assert
        Assert.Equal(account.Id, result.Value.Id);
        await _cacheService.Received(1).SetAsync(
            AccountCacheKeys.ById(account.Id),
            result.Value,
            TimeSpan.FromHours(12),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetById_WhenAccountDoesNotExist_ReturnsNotFoundAndCachesNothing()
    {
        // Act
        var result = await _accountService.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);

        // Assert
        Assert.Equal(AccountErrors.NotFound, result.Error);
        await _cacheService.DidNotReceiveWithAnyArgs().SetAsync<AccountResponse>(default!, default!, default, default);
    }

    [Fact]
    public async Task Update_WithValidRequest_SavesEventThenInvalidatesCache()
    {
        // Arrange
        var account = new Account(TestData.HolderName, TestData.ValidCpf);
        _accountRepository.FindByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);
        var request = new UpdateAccountRequest("Maria Souza", AccountStatus.Inactive);

        // Act
        var result = await _accountService.UpdateAsync(account.Id, request, CancellationToken.None);

        // Assert
        Assert.Equal("Maria Souza", result.Value.HolderName);
        Assert.Equal(AccountStatus.Inactive, result.Value.Status);
        Received.InOrder(() =>
        {
            _eventOutbox.Enqueue(Arg.Is<AccountUpdatedEvent>(@event => @event.AccountId == account.Id && @event.Status == AccountStatus.Inactive));
            _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
            _cacheService.RemoveAsync(AccountCacheKeys.ById(account.Id), Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Update_WithUndefinedStatus_ReturnsValidationError()
    {
        // Arrange
        var request = new UpdateAccountRequest(TestData.HolderName, (AccountStatus)99);

        // Act
        var result = await _accountService.UpdateAsync(Guid.NewGuid(), request, CancellationToken.None);

        // Assert
        Assert.Equal(AccountErrors.InvalidStatus, result.Error);
        await _accountRepository.DidNotReceive().FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_WhenAccountDoesNotExist_ReturnsNotFound()
    {
        // Arrange
        var request = new UpdateAccountRequest(TestData.HolderName, AccountStatus.Active);

        // Act
        var result = await _accountService.UpdateAsync(Guid.NewGuid(), request, CancellationToken.None);

        // Assert
        Assert.Equal(AccountErrors.NotFound, result.Error);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_WhenAccountExists_RemovesItSavesEventThenInvalidatesCache()
    {
        // Arrange
        var account = new Account(TestData.HolderName, TestData.ValidCpf);
        _accountRepository.FindByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);

        // Act
        var result = await _accountService.DeleteAsync(account.Id, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Received.InOrder(() =>
        {
            _accountRepository.Remove(account);
            _eventOutbox.Enqueue(Arg.Is<AccountDeletedEvent>(@event => @event.AccountId == account.Id));
            _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
            _cacheService.RemoveAsync(AccountCacheKeys.ById(account.Id), Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Delete_WhenAccountDoesNotExist_ReturnsNotFound()
    {
        // Act
        var result = await _accountService.DeleteAsync(Guid.NewGuid(), CancellationToken.None);

        // Assert
        Assert.Equal(AccountErrors.NotFound, result.Error);
        _accountRepository.DidNotReceiveWithAnyArgs().Remove(default!);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task List_WithInvalidPagination_ReturnsValidationError(int page, int pageSize)
    {
        // Act
        var result = await _accountService.ListAsync(page, pageSize, CancellationToken.None);

        // Assert
        Assert.Equal(AccountErrors.InvalidPagination, result.Error);
    }

    [Fact]
    public async Task List_WithValidPagination_SkipsPreviousPages()
    {
        // Arrange
        var account = new Account(TestData.HolderName, TestData.ValidCpf);
        _accountRepository.ListAsync(10, 10, Arg.Any<CancellationToken>()).Returns([account]);
        _accountRepository.CountAsync(Arg.Any<CancellationToken>()).Returns(11);

        // Act
        var result = await _accountService.ListAsync(2, 10, CancellationToken.None);

        // Assert
        Assert.Single(result.Value.Items);
        Assert.Equal(11, result.Value.TotalCount);
        Assert.Equal(2, result.Value.Page);
    }
}
