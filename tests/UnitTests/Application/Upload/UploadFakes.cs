using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Documents.Upload;
using DocumentIntelligence.Domain.Categories;
using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.UnitTests.Application.Upload;

/// <summary>In-memory stand-ins for the upload ports (categories: only ExistsAsync); SaveChanges "commits" pending changes.</summary>
public sealed class UploadFakes : IDocumentFileStore, IDocumentRepository, ICategoryRepository, IUploadIdempotency, IProcessingRequests, IUnitOfWork
{
    private readonly List<Document> _pendingDocuments = [];
    private readonly List<Guid> _pendingRequests = [];
    private readonly List<(string User, string Key, Guid DocumentId)> _pendingKeys = [];

    public Dictionary<Guid, (byte[] Content, string ContentType)> Files { get; } = [];

    public Dictionary<Guid, Document> Documents { get; } = [];

    public List<Guid> ProcessingRequests { get; } = [];

    public Dictionary<(string User, string Key), Guid> Keys { get; } = [];

    public HashSet<Guid> Categories { get; } = [];

    public List<Guid> DeletedFiles { get; } = [];

    /// <summary>Thrown by the next SaveChanges, then cleared.</summary>
    public Exception? FailNextSave { get; set; }

    /// <summary>Thrown by SaveAsync after the stream was read.</summary>
    public Exception? FailFileSave { get; set; }

    /// <summary>Wraps exceptions from reading the upload stream, as a storage SDK might.</summary>
    public bool WrapStreamErrors { get; set; }

    /// <summary>Runs inside SaveChanges before committing, to simulate a concurrent request.</summary>
    public Action? BeforeSave { get; set; }

    public async Task SaveAsync(Guid documentId, Stream content, string contentType, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        Files[documentId] = ([], contentType); // Partially written, like a failed block upload.
        try
        {
            await content.CopyToAsync(buffer, cancellationToken);
        }
        catch (IOException e) when (WrapStreamErrors)
        {
            throw new InvalidOperationException("Upload failed.", e);
        }

        if (FailFileSave is { } failure)
        {
            throw failure;
        }

        Files[documentId] = (buffer.ToArray(), contentType);
    }

    public Task<Stream?> OpenReadAsync(Guid documentId, CancellationToken cancellationToken) =>
        Task.FromResult<Stream?>(Files.TryGetValue(documentId, out var file) ? new MemoryStream(file.Content) : null);

    public Task DeleteAsync(Guid documentId, CancellationToken cancellationToken)
    {
        DeletedFiles.Add(documentId);
        Files.Remove(documentId);
        return Task.CompletedTask;
    }

    public Task<Document?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Documents.GetValueOrDefault(id));

    public void Add(Document document) => _pendingDocuments.Add(document);

    public Task<Document?> GetForProcessingAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Documents.GetValueOrDefault(id));

    public Task<IReadOnlyList<Guid>> ListStuckInProcessingAsync(DateTimeOffset startedBefore, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<Document?> GetIncludingDeletedAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Documents.GetValueOrDefault(id));

    public Task<IReadOnlyList<CategoryWithCount>> ListWithCountsAsync(CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    Task<Category?> ICategoryRepository.GetAsync(Guid id, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Categories.Contains(id));

    public Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public void Add(Category category) => throw new NotSupportedException();

    public Task RemoveAsync(Category category, Guid replacementId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<Guid?> FindDocumentAsync(string uploadedBy, string key, CancellationToken cancellationToken) =>
        Task.FromResult(Keys.TryGetValue((uploadedBy, key), out var id) ? id : (Guid?)null);

    public void Remember(string uploadedBy, string key, Guid documentId) => _pendingKeys.Add((uploadedBy, key, documentId));

    public void Request(Guid documentId) => _pendingRequests.Add(documentId);

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        BeforeSave?.Invoke();

        if (FailNextSave is { } failure)
        {
            FailNextSave = null;
            Discard();
            throw failure;
        }

        if (_pendingKeys.Any(k => Keys.ContainsKey((k.User, k.Key))))
        {
            Discard();
            throw new DuplicateIdempotencyKeyException();
        }

        foreach (var document in _pendingDocuments)
        {
            Documents.Add(document.Id, document);
        }

        ProcessingRequests.AddRange(_pendingRequests);
        foreach (var (user, key, documentId) in _pendingKeys)
        {
            Keys[(user, key)] = documentId;
        }

        Discard();
        return Task.CompletedTask;
    }

    private void Discard()
    {
        _pendingDocuments.Clear();
        _pendingRequests.Clear();
        _pendingKeys.Clear();
    }
}
