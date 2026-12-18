namespace DocumentIntelligence.Application.Documents;

/// <summary>
/// Requests (re)processing of a document. A request is recorded in the current unit of work and
/// committed together with the document change by <see cref="IUnitOfWork.SaveChangesAsync"/>
/// (transactional outbox, NFR-REL-3); it is sent to the processing queue after the commit.
/// </summary>
public interface IProcessingRequests
{
    /// <summary>Records a <see cref="ProcessDocument"/> request. Does no I/O by itself.</summary>
    void Request(Guid documentId);
}
