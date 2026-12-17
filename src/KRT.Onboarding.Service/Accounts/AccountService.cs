using KRT.Onboarding.Domain.Accounts;
using KRT.Onboarding.Domain.Accounts.Events;
using KRT.Onboarding.Domain.Common;
using KRT.Onboarding.Domain.Contracts;
using KRT.Onboarding.Service.Caching;
using KRT.Onboarding.Service.Validation;

namespace KRT.Onboarding.Service.Accounts;

/// <summary>
/// Account business rules. Every write stores its event in the outbox within the same transaction
/// and every read goes through the cache first.
/// </summary>
internal sealed class AccountService(
    IAccountRepository accountRepository,
    IUnitOfWork unitOfWork,
    IEventOutbox eventOutbox,
    ICacheService cacheService,
    CacheExpirationPolicy cacheExpirationPolicy,
    TimeProvider timeProvider) : IAccountService
{
    public async Task<Result<AccountResponse>> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        var validation = AccountValidator.Validate(request);
        if (validation.IsFailure)
        {
            return Result.Failure<AccountResponse>(validation.Error);
        }

        var cpf = CpfValidator.Normalize(request.Cpf);
        if (await accountRepository.ExistsByCpfAsync(cpf, cancellationToken))
        {
            return Result.Failure<AccountResponse>(AccountErrors.CpfAlreadyRegistered);
        }

        var account = new Account(request.HolderName.Trim(), cpf);

        await accountRepository.AddAsync(account, cancellationToken);
        eventOutbox.Enqueue(new AccountCreatedEvent(account, timeProvider.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(AccountResponse.FromAccount(account));
    }

    public async Task<Result<AccountResponse>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var cacheKey = AccountCacheKeys.ById(id);

        var cachedAccount = await cacheService.GetAsync<AccountResponse>(cacheKey, cancellationToken);
        if (cachedAccount is not null)
        {
            return Result.Success(cachedAccount);
        }

        var account = await accountRepository.GetByIdAsNoTrackingAsync(id, cancellationToken);
        if (account is null)
        {
            return Result.Failure<AccountResponse>(AccountErrors.NotFound);
        }

        var response = AccountResponse.FromAccount(account);
        await cacheService.SetAsync(
            cacheKey,
            response,
            cacheExpirationPolicy.GetTimeToLiveUntilEndOfDay(),
            cancellationToken);

        return Result.Success(response);
    }

    public async Task<Result<PagedResponse<AccountResponse>>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        if (page < 1 || pageSize is < 1 or > AccountRules.MaxPageSize)
        {
            return Result.Failure<PagedResponse<AccountResponse>>(AccountErrors.InvalidPagination);
        }

        var accounts = await accountRepository.ListAsync((page - 1) * pageSize, pageSize, cancellationToken);
        var totalCount = await accountRepository.CountAsync(cancellationToken);

        var items = accounts.Select(AccountResponse.FromAccount).ToList();
        return Result.Success(new PagedResponse<AccountResponse>(items, page, pageSize, totalCount));
    }

    public async Task<Result<AccountResponse>> UpdateAsync(Guid id, UpdateAccountRequest request, CancellationToken cancellationToken)
    {
        var validation = AccountValidator.Validate(request);
        if (validation.IsFailure)
        {
            return Result.Failure<AccountResponse>(validation.Error);
        }

        var account = await accountRepository.FindByIdAsync(id, cancellationToken);
        if (account is null)
        {
            return Result.Failure<AccountResponse>(AccountErrors.NotFound);
        }

        account.Update(request.HolderName.Trim(), request.Status);

        eventOutbox.Enqueue(new AccountUpdatedEvent(account, timeProvider.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cacheService.RemoveAsync(AccountCacheKeys.ById(id), cancellationToken);

        return Result.Success(AccountResponse.FromAccount(account));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var account = await accountRepository.FindByIdAsync(id, cancellationToken);
        if (account is null)
        {
            return Result.Failure(AccountErrors.NotFound);
        }

        accountRepository.Remove(account);

        eventOutbox.Enqueue(new AccountDeletedEvent(account, timeProvider.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cacheService.RemoveAsync(AccountCacheKeys.ById(id), cancellationToken);

        return Result.Success();
    }
}
