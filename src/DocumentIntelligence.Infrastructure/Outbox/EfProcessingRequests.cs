using System.Text.Json;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Infrastructure.Persistence;

namespace DocumentIntelligence.Infrastructure.Outbox;

/// <summary>Records processing requests as outbox rows in the scoped context.</summary>
internal sealed class EfProcessingRequests(DocumentIntelligenceDbContext context, TimeProvider time) : IProcessingRequests
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void Request(Guid documentId)
    {
        var now = time.GetUtcNow();
        var message = new ProcessDocument(documentId, Guid.CreateVersion7(), now);

        context.OutboxMessages.Add(new OutboxMessage(
            message.RequestId,
            ProcessDocument.MessageType,
            JsonSerializer.Serialize(message, JsonOptions),
            documentId.ToString("D"),
            now));
    }
}
