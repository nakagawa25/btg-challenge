using KRT.Onboarding.Domain.Common;

namespace KRT.Onboarding.Service.Accounts;

public static class AccountErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Account.NotFound", "The account was not found.");

    public static readonly Error CpfAlreadyRegistered =
        Error.Conflict("Account.CpfAlreadyRegistered", "An account with this CPF already exists.");

    public static readonly Error InvalidCpf =
        Error.Validation("Account.InvalidCpf", "The CPF is invalid.");

    public static readonly Error InvalidHolderName = Error.Validation(
        "Account.InvalidHolderName",
        $"The holder name must have between {AccountRules.HolderNameMinLength} and {AccountRules.HolderNameMaxLength} characters.");

    public static readonly Error InvalidStatus =
        Error.Validation("Account.InvalidStatus", "The account status is invalid.");

    public static readonly Error InvalidPagination = Error.Validation(
        "Account.InvalidPagination",
        $"Page must be greater than zero and page size must be between 1 and {AccountRules.MaxPageSize}.");
}
