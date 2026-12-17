using Amazon.SimpleNotificationService;
using KRT.Onboarding.Domain.Contracts;
using KRT.Onboarding.Infrastructure.Caching;
using KRT.Onboarding.Infrastructure.Messaging;
using KRT.Onboarding.Infrastructure.Outbox;
using KRT.Onboarding.Infrastructure.Persistence;
using KRT.Onboarding.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace KRT.Onboarding.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);

        return services
            .AddPersistence(configuration)
            .AddCaching(configuration)
            .AddMessaging(configuration);
    }

    private static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DatabaseSettings>(configuration.GetSection(DatabaseSettings.SectionName));

        services.AddDbContext<OnboardingDbContext>(options =>
            options.UseNpgsql(GetRequiredConnectionString(configuration, "Onboarding")));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAccountRepository, AccountRepository>();

        return services;
    }

    private static IServiceCollection AddCaching(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = GetRequiredConnectionString(configuration, "Redis");
            options.InstanceName = "krt-onboarding:";
        });

        services.AddSingleton<ICacheService, RedisCacheService>();

        return services;
    }

    private static IServiceCollection AddMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MessagingSettings>(configuration.GetSection(MessagingSettings.SectionName));
        services.Configure<OutboxSettings>(configuration.GetSection(OutboxSettings.SectionName));

        // Region, credentials and the optional ServiceURL (LocalStack) come from the "AWS" section
        // or from the default AWS credential chain (environment variables, IAM role on ECS).
        services.AddDefaultAWSOptions(configuration.GetAWSOptions());
        services.AddAWSService<IAmazonSimpleNotificationService>();

        services.AddScoped<IEventOutbox, EventOutbox>();
        services.AddScoped<IMessagePublisher, SnsMessagePublisher>();
        services.AddScoped<OutboxProcessor>();

        var outboxSettings = configuration.GetSection(OutboxSettings.SectionName).Get<OutboxSettings>() ?? new OutboxSettings();
        if (outboxSettings.PublisherEnabled)
        {
            services.AddHostedService<OutboxPublisherService>();
        }

        return services;
    }

    private static string GetRequiredConnectionString(IConfiguration configuration, string name) =>
        configuration.GetConnectionString(name)
        ?? throw new InvalidOperationException($"Connection string '{name}' is not configured.");
}
