namespace DocumentIntelligence.Domain.Documents;

/// <summary>
/// Who set a document's category. A category set by a user is never overwritten by
/// automatic classification (PRC-8).
/// </summary>
public enum CategorySource
{
    Automatic = 1,
    User = 2,
}
