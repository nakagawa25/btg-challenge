using KRT.Onboarding.Domain.Accounts;
using KRT.Onboarding.Domain.Common;
using KRT.Onboarding.Service.Accounts;

namespace KRT.Onboarding.Service.Validation;

internal static class AccountValidator
{
    public static Result Validate(CreateAccountRequest request)
    {
        if (!IsHolderNameValid(request.HolderName))
        {
            return Result.Failure(AccountErrors.InvalidHolderName);
        }

        return CpfValidator.IsValid(request.Cpf)
            ? Result.Success()
            : Result.Failure(AccountErrors.InvalidCpf);
    }

    public static Result Validate(UpdateAccountRequest request)
    {
        if (!IsHolderNameValid(request.HolderName))
        {
            return Result.Failure(AccountErrors.InvalidHolderName);
        }

        return Enum.IsDefined(request.Status)
            ? Result.Success()
            : Result.Failure(AccountErrors.InvalidStatus);
    }

    private static bool IsHolderNameValid(string? holderName)
    {
        var length = holderName?.Trim().Length ?? 0;
        return length is >= AccountRules.HolderNameMinLength and <= AccountRules.HolderNameMaxLength;
    }
}
