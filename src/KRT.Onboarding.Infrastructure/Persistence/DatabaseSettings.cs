namespace KRT.Onboarding.Infrastructure.Persistence;

public sealed class DatabaseSettings
{
    public const string SectionName = "Database";

    /// <summary>Applies pending migrations when the API starts. Meant for local environments only.</summary>
    public bool ApplyMigrationsOnStartup { get; init; }
}
