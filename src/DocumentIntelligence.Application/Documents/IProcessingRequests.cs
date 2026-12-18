namespace DocumentIntelligence.Application.Documents;

/// <summary>
/// Requests (re)processing of a document. The request is stored with the current unit of work
/// (outbox) and sent to the processing queue after <see cref="IUnitOfWork.SaveChangesAsync"/> commits.
/// </summary>
public interface IProcessingRequests
{
    void Request(Guid documentId);
}
