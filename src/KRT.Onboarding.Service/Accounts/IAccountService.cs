using KRT.Onboarding.Domain.Common;

namespace KRT.Onboarding.Service.Accounts;

public interface IAccountService
{
    Task<Result<AccountResponse>> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken);

    Task<Result<AccountResponse>> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<PagedResponse<AccountResponse>>> ListAsync(int page, int pageSize, CancellationToken cancellationToken);

    Task<Result<AccountResponse>> UpdateAsync(Guid id, UpdateAccountRequest request, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
