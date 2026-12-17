using System.Text.Json;
using KRT.Onboarding.Domain.Accounts;
using KRT.Onboarding.Domain.Accounts.Events;
using KRT.Onboarding.Infrastructure.Outbox;
using Microsoft.Extensions.Time.Testing;

namespace KRT.Onboarding.Tests.Infrastructure;

public sealed class EventOutboxTests
{
    [Fact]
    public void Enqueue_WithAccountEvent_AddsOutboxMessageWithFullPayload()
    {
        // Arrange
        using var dbContext = InMemoryDbContextFactory.Create(new FakeTimeProvider(TestData.Now));
        var account = new Account(TestData.HolderName, TestData.ValidCpf);
        var createdEvent = new AccountCreatedEvent(account, TestData.Now);

        // Act
        new EventOutbox(dbContext).Enqueue(createdEvent);

        // Assert
        var message = Assert.Single(dbContext.ChangeTracker.Entries<OutboxMessage>()).Entity;
        Assert.Equal(createdEvent.EventId, message.Id);
        Assert.Equal(nameof(AccountCreatedEvent), message.EventType);

        using var payload = JsonDocument.Parse(message.Payload);
        Assert.Equal(account.Id, payload.RootElement.GetProperty("accountId").GetGuid());
        Assert.Equal(TestData.ValidCpf, payload.RootElement.GetProperty("cpf").GetString());
        Assert.Equal("Active", payload.RootElement.GetProperty("status").GetString());
        Assert.Equal(nameof(AccountCreatedEvent), payload.RootElement.GetProperty("eventType").GetString());
    }
}
