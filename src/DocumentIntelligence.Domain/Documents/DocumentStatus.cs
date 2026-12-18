namespace DocumentIntelligence.Domain.Documents;

/// <summary>
/// Processing status of a document: Queued, then Processing, then Completed or Failed (PRC-2).
/// </summary>
public enum DocumentStatus
{
    Queued = 0,
    Processing = 1,
    Completed = 2,
    Failed = 3,
}
