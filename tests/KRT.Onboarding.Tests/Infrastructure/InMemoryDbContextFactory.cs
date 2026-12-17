using KRT.Onboarding.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KRT.Onboarding.Tests.Infrastructure;

internal static class InMemoryDbContextFactory
{
    public static OnboardingDbContext Create(TimeProvider timeProvider)
    {
        var options = new DbContextOptionsBuilder<OnboardingDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new OnboardingDbContext(options, timeProvider);
    }
}
