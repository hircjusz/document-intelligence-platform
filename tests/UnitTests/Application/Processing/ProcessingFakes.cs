using DocumentIntelligence.Application.Classification;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Documents.Processing;
using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.UnitTests.Application.Processing;

/// <summary>In-memory ports for the processing use cases.</summary>
public sealed class ProcessingFakes : IDocumentRepository, IDocumentFileStore, IUnitOfWork, ITextExtractor, IDocumentClassifier
{
    public static readonly Guid InvoicesId = Guid.NewGuid();

    public static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Returned by the first load; later loads use <see cref="Reload"/> when it is set.</summary>
    public Document? Document { get; set; }

    /// <summary>Simulates reading the row again after a concurrency conflict.</summary>
    public Func<Document?>? Reload { get; set; }

    public int Loads { get; private set; }

    public Dictionary<Guid, byte[]> Files { get; } = [];

    /// <summary>Thrown by the next saves, in order.</summary>
    public Queue<Exception> SaveFailures { get; } = new();

    /// <summary>Runs at the start of every save, with the document as it is about to be saved.</summary>
    public Action<Document?>? BeforeSave { get; set; }

    public List<DocumentStatus> SavedStatuses { get; } = [];

    public List<Guid> StuckIds { get; } = [];

    public int Extractions { get; private set; }

    public Func<TextExtractionRequest, CancellationToken, Task<TextExtractionResult>> Extract { get; set; } =
        (_, _) => Task.FromResult(Pages(("Faktura VAT nr 1, termin płatności 14 dni", TextSource.TextLayer, 1d)));

    public static TextExtractionResult Pages(params (string Text, TextSource Source, double Confidence)[] pages) =>
        TextExtractionResult.Success([.. pages.Select((p, i) => new ExtractedPage(i + 1, p.Text, p.Source, p.Confidence))]);

    public static Document NewDocument(string contentType = "application/pdf", Guid? id = null)
    {
        return DocumentIntelligence.Domain.Documents.Document.Upload(
            id ?? Guid.NewGuid(), "Faktura", "faktura.pdf", contentType, 1024, DocumentLanguage.Auto, [], null, "user-1", Now);
    }

    /// <summary>A queued document with an original file.</summary>
    public Document AddQueued(string contentType = "application/pdf")
    {
        var document = NewDocument(contentType);
        Document = document;
        Files[document.Id] = [1, 2, 3];
        return document;
    }

    public Task<Document?> GetForProcessingAsync(Guid id, CancellationToken cancellationToken)
    {
        Loads++;
        var document = Loads > 1 && Reload is not null ? Reload() : Document;
        Document = document;
        return Task.FromResult(document?.Id == id ? document : null);
    }

    public Task<IReadOnlyList<Guid>> ListStuckInProcessingAsync(DateTimeOffset startedBefore, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Guid>>([.. StuckIds.Take(limit)]);

    public Task<Document?> GetAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<Document?> GetIncludingDeletedAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();

    public void Add(Document document) => throw new NotSupportedException();

    public Task SaveAsync(Guid documentId, Stream content, string contentType, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    /// <summary>Thrown by the next file reads, in order (a storage outage).</summary>
    public Queue<Exception> OpenFailures { get; } = new();

    public Task<Stream?> OpenReadAsync(Guid documentId, CancellationToken cancellationToken)
    {
        if (OpenFailures.TryDequeue(out var failure))
        {
            throw failure;
        }

        return Task.FromResult<Stream?>(Files.TryGetValue(documentId, out var content) ? new MemoryStream(content) : null);
    }

    public Task DeleteAsync(Guid documentId, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        BeforeSave?.Invoke(Document);
        if (SaveFailures.TryDequeue(out var failure))
        {
            throw failure;
        }

        SavedStatuses.Add(Document!.Status);
        return Task.CompletedTask;
    }

    /// <summary>Page texts passed to the classifier, one entry per call.</summary>
    public List<IReadOnlyList<string>> Classified { get; } = [];

    public Func<IReadOnlyList<string>, ClassificationResult> Classify { get; set; } =
        _ => new ClassificationResult(InvoicesId, 0.75);

    public Task<ClassificationResult> ClassifyAsync(IReadOnlyList<string> pageTexts, CancellationToken cancellationToken)
    {
        Classified.Add(pageTexts);
        return Task.FromResult(Classify(pageTexts));
    }

    public Task<TextExtractionResult> ExtractAsync(TextExtractionRequest request, CancellationToken cancellationToken)
    {
        Extractions++;
        return Extract(request, cancellationToken);
    }
}
