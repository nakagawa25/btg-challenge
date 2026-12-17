using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace KRT.Onboarding.Infrastructure.Outbox;

/// <summary>
/// Background process that runs inside the API and polls the outbox table.
/// It can be moved to a dedicated Worker Service without changing <see cref="OutboxProcessor"/>.
/// </summary>
internal sealed partial class OutboxPublisherService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<OutboxSettings> settings,
    ILogger<OutboxPublisherService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(settings.Value.PollingInterval, timeProvider);

        do
        {
            await ProcessBatchAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessBatchAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<OutboxProcessor>();
            await processor.ProcessPendingMessagesAsync(stoppingToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // An unavailable database must not stop the publisher: the next tick tries again.
            LogBatchFailed(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox batch processing failed.")]
    private static partial void LogBatchFailed(ILogger logger, Exception exception);
}
