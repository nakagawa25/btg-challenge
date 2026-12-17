namespace KRT.Onboarding.Service.Accounts;

public sealed record PagedResponse<TItem>(IReadOnlyList<TItem> Items, int Page, int PageSize, int TotalCount);
