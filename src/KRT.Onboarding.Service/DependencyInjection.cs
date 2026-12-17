using KRT.Onboarding.Service.Accounts;
using KRT.Onboarding.Service.Caching;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace KRT.Onboarding.Service;

public static class DependencyInjection
{
    public static IServiceCollection AddServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<CacheSettings>(configuration.GetSection(CacheSettings.SectionName));

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<CacheExpirationPolicy>();
        services.AddScoped<IAccountService, AccountService>();

        return services;
    }
}
