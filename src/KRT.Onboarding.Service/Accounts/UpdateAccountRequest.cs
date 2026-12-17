using KRT.Onboarding.Domain.Accounts;

namespace KRT.Onboarding.Service.Accounts;

public sealed record UpdateAccountRequest(string HolderName, AccountStatus Status);
