using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Domain;

namespace DocumentIntelligence.Application.Documents;

/// <summary>
/// "Process again" (PRC-7): puts a Completed or Failed document back in the queue. The processing
/// request is committed with the status change in one unit of work (outbox).
/// </summary>
public sealed class ReprocessDocument(IDocumentRepository documents, IProcessingRequests processing, IUnitOfWork unitOfWork)
{
    public async Task ExecuteAsync(Guid id, CancellationToken cancellationToken)
    {
        var document = await documents.GetAsync(id, cancellationToken) ?? throw NotFoundException.Document(id);
        try
        {
            document.Reprocess();
        }
        catch (DomainException exception)
        {
            throw new ConflictException(
                $"The document is {document.Status}; only completed or failed documents can be processed again.",
                exception);
        }

        processing.Request(document.Id);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
