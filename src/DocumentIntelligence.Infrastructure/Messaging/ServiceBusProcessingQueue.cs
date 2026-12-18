using Azure.Messaging.ServiceBus;

namespace DocumentIntelligence.Infrastructure.Messaging;

internal sealed class ServiceBusProcessingQueue(ServiceBusSender sender) : IProcessingQueue
{
    public Task SendAsync(string messageId, string type, string jsonPayload, string correlationId, CancellationToken cancellationToken)
    {
        var message = new ServiceBusMessage(BinaryData.FromString(jsonPayload))
        {
            MessageId = messageId,
            Subject = type,
            CorrelationId = correlationId,
            ContentType = "application/json",
        };

        return sender.SendMessageAsync(message, cancellationToken);
    }
}
