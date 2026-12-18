using Azure.Messaging.ServiceBus;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Infrastructure.Messaging;

namespace DocumentIntelligence.UnitTests.Infrastructure.Messaging;

public sealed class ProcessingQueueConsumerTests
{
    [Fact]
    public void Reads_a_process_document_message_as_the_outbox_writes_it()
    {
        var documentId = Guid.NewGuid();
        var message = Message(ProcessDocument.MessageType, $$"""{"documentId":"{{documentId}}","requestId":"{{Guid.NewGuid()}}","requestedAt":"2026-12-18T09:00:00+00:00"}""");

        Assert.True(ProcessingQueueConsumer.TryRead(message, out var request));
        Assert.Equal(documentId, request.DocumentId);
    }

    [Theory]
    [InlineData("SomethingElse", """{"documentId":"6f1c6a4e-6d4b-4b8e-9a37-0d1f3f2a9b11"}""")]
    [InlineData("ProcessDocument", "not json")]
    [InlineData("ProcessDocument", """{"documentId":"00000000-0000-0000-0000-000000000000"}""")]
    [InlineData("ProcessDocument", "null")]
    public void Rejects_malformed_messages(string subject, string body) =>
        Assert.False(ProcessingQueueConsumer.TryRead(Message(subject, body), out _));

    [Theory]
    [InlineData(1, 5, false)]
    [InlineData(4, 5, false)]
    [InlineData(5, 5, true)]
    [InlineData(7, 5, true)]
    [InlineData(1, 0, true)]
    public void The_last_attempt_is_the_configured_maximum(int deliveryCount, int maxAttempts, bool last) =>
        Assert.Equal(last, RetryPolicy.IsLastAttempt(deliveryCount, maxAttempts));

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 8)]
    [InlineData(5, 30)]
    public void Back_off_doubles_up_to_the_cap(int deliveryCount, int expectedSeconds) =>
        Assert.Equal(
            TimeSpan.FromSeconds(expectedSeconds),
            RetryPolicy.Delay(deliveryCount, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(30)));

    private static ServiceBusReceivedMessage Message(string subject, string body) =>
        ServiceBusModelFactory.ServiceBusReceivedMessage(body: BinaryData.FromString(body), subject: subject);
}
