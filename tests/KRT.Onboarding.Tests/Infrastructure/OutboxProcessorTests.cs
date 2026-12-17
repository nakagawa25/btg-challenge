using KRT.Onboarding.Infrastructure.Messaging;
using KRT.Onboarding.Infrastructure.Outbox;
using KRT.Onboarding.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace KRT.Onboarding.Tests.Infrastructure;

public sealed class OutboxProcessorTests : IDisposable
{
    private readonly OutboxSettings _settings = new() { MaxAttempts = 5, RetryInterval = TimeSpan.FromMinutes(15) };
    private readonly FakeTimeProvider _timeProvider = new(TestData.Now);
    private readonly IMessagePublisher _messagePublisher = Substitute.For<IMessagePublisher>();
    private readonly OnboardingDbContext _dbContext;
    private readonly OutboxProcessor _outboxProcessor;

    public OutboxProcessorTests()
    {
        _dbContext = InMemoryDbContextFactory.Create(_timeProvider);
        _outboxProcessor = new OutboxProcessor(
            _dbContext,
            _messagePublisher,
            _timeProvider,
            Options.Create(_settings),
            NullLogger<OutboxProcessor>.Instance);
    }

    public void Dispose() => _dbContext.Dispose();

    [Fact]
    public async Task ProcessPendingMessages_WhenPublishSucceeds_MarksMessageAsProcessed()
    {
        // Arrange
        var message = await AddMessageAsync();

        // Act
        var processedCount = await _outboxProcessor.ProcessPendingMessagesAsync(CancellationToken.None);

        // Assert
        Assert.Equal(1, processedCount);
        Assert.Equal(TestData.Now, message.ProcessedAt);
        await _messagePublisher.Received(1).PublishAsync(message.Id, message.EventType, message.Payload, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessPendingMessages_WhenPublishFails_SchedulesRetryAfterRetryInterval()
    {
        // Arrange
        var message = await AddMessageAsync();
        SetupPublishFailure();

        // Act
        await _outboxProcessor.ProcessPendingMessagesAsync(CancellationToken.None);

        // Assert
        Assert.Null(message.ProcessedAt);
        Assert.Equal(1, message.Attempts);
        Assert.Equal(TestData.Now.AddMinutes(15), message.NextAttemptAt);
        Assert.Equal("Broker unavailable", message.LastError);
    }

    [Fact]
    public async Task ProcessPendingMessages_BeforeRetryInterval_DoesNotRetry()
    {
        // Arrange
        await AddMessageAsync();
        SetupPublishFailure();
        await _outboxProcessor.ProcessPendingMessagesAsync(CancellationToken.None);
        _messagePublisher.ClearReceivedCalls();

        // Act
        _timeProvider.Advance(TimeSpan.FromMinutes(14));
        var processedCount = await _outboxProcessor.ProcessPendingMessagesAsync(CancellationToken.None);

        // Assert
        Assert.Equal(0, processedCount);
        await _messagePublisher.DidNotReceiveWithAnyArgs().PublishAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task ProcessPendingMessages_WhenEveryAttemptFails_DeadLettersMessage()
    {
        // Arrange
        var message = await AddMessageAsync();
        SetupPublishFailure();

        // Act
        for (var attempt = 1; attempt <= _settings.MaxAttempts; attempt++)
        {
            await _outboxProcessor.ProcessPendingMessagesAsync(CancellationToken.None);
            _timeProvider.Advance(_settings.RetryInterval);
        }

        var processedAfterDeadLetter = await _outboxProcessor.ProcessPendingMessagesAsync(CancellationToken.None);

        // Assert
        Assert.Equal(_settings.MaxAttempts, message.Attempts);
        Assert.NotNull(message.DeadLetteredAt);
        Assert.Null(message.NextAttemptAt);
        Assert.Equal(0, processedAfterDeadLetter);
        await _messagePublisher.ReceivedWithAnyArgs(_settings.MaxAttempts).PublishAsync(default, default!, default!, default);
    }

    private async Task<OutboxMessage> AddMessageAsync()
    {
        var message = new OutboxMessage(Guid.NewGuid(), "AccountCreatedEvent", "{}", TestData.Now);
        _dbContext.OutboxMessages.Add(message);
        await _dbContext.SaveChangesAsync();
        return message;
    }

    private void SetupPublishFailure() =>
        _messagePublisher
            .PublishAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Broker unavailable"));
}
