using DocumentIntelligence.Application.Classification;
using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Domain.Documents;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.Application.Documents.Processing;

/// <summary>
/// Handles a <see cref="ProcessDocument"/> message (PRC-1 to PRC-6): marks the document Processing,
/// extracts its text page by page and stores it, or fails it with an engine-neutral reason. A completed
/// document gets an automatic category from <see cref="IDocumentClassifier"/> unless a user chose one (PRC-8).
/// <para>
/// Delivery is at least once, so the handler is idempotent (PRC-5): a message for a Completed or
/// Failed document does nothing, and each attempt gets its own ID, so that when two deliveries of
/// the same request overlap only the newest attempt's result is stored. Pages are replaced in the
/// same transaction that sets the status. An exception means a transient fault: the caller retries
/// the message and calls <see cref="FailAfterRetriesAsync"/> when the retries run out (PRC-6).
/// </para>
/// </summary>
public sealed class ProcessDocumentHandler(
    IDocumentRepository documents,
    IDocumentFileStore files,
    ITextExtractor extractor,
    IDocumentClassifier classifier,
    IUnitOfWork unitOfWork,
    IOptions<ProcessingOptions> options,
    TimeProvider time)
{
    // Saving the result can collide with a user editing the document (rename, tags); the result is
    // then applied again to a fresh copy. Each round needs another concurrent change to fail.
    private const int MaxFinishRounds = 3;

    public async Task<ProcessingOutcome> HandleAsync(ProcessDocument message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        var document = await documents.GetForProcessingAsync(message.DocumentId, cancellationToken);
        if (document is null)
        {
            return ProcessingOutcome.Of(ProcessingResult.DocumentNotFound);
        }

        if (document.Status is DocumentStatus.Completed or DocumentStatus.Failed)
        {
            return ProcessingOutcome.Of(ProcessingResult.AlreadyProcessed);
        }

        var attemptId = Guid.NewGuid();
        document.StartProcessing(attemptId, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var extraction = await ExtractAsync(document, cancellationToken);
        var classification = extraction.Succeeded && document.CategorySource != CategorySource.User
            ? await classifier.ClassifyAsync([.. extraction.Pages.Select(p => p.Text)], cancellationToken)
            : null;

        return await FinishAsync(document, attemptId, extraction, classification, cancellationToken);
    }

    /// <summary>
    /// Called when a message has failed on every delivery: fails the document with
    /// <see cref="FailureReason.ProcessingError"/> unless it already finished (PRC-6).
    /// </summary>
    /// <returns>True when the document was failed by this call.</returns>
    public async Task<bool> FailAfterRetriesAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var document = await documents.GetForProcessingAsync(documentId, cancellationToken);
        if (document is null || document.Status is DocumentStatus.Completed or DocumentStatus.Failed)
        {
            return false;
        }

        var now = time.GetUtcNow();
        if (document.Status == DocumentStatus.Queued)
        {
            document.StartProcessing(Guid.NewGuid(), now);
        }

        document.Fail(FailureReason.ProcessingError, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<TextExtractionResult> ExtractAsync(Document document, CancellationToken cancellationToken)
    {
        var content = await files.OpenReadAsync(document.Id, cancellationToken);
        if (content is null)
        {
            // The original is written before the document is queued; without it no retry can help.
            return TextExtractionResult.Failed(FailureReason.ProcessingError);
        }

        await using (content)
        {
            using var timeout = new CancellationTokenSource(options.Value.ExtractionTimeout, time);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
            try
            {
                var result = await extractor.ExtractAsync(
                    new TextExtractionRequest(content, document.ContentType, document.Language),
                    linked.Token);

                if (result.Succeeded && TextQuality.Assess(result.Pages, options.Value) is { } unreadable)
                {
                    return TextExtractionResult.Failed(unreadable);
                }

                return result;
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                return TextExtractionResult.Failed(FailureReason.ProcessingError);
            }
        }
    }

    private async Task<ProcessingOutcome> FinishAsync(
        Document document,
        Guid attemptId,
        TextExtractionResult extraction,
        ClassificationResult? classification,
        CancellationToken cancellationToken)
    {
        for (var round = 1; ; round++)
        {
            if (!document.IsProcessingAttempt(attemptId))
            {
                return ProcessingOutcome.Of(ProcessingResult.Superseded);
            }

            var now = time.GetUtcNow();
            ProcessingOutcome outcome;
            if (extraction.Failure is { } reason)
            {
                document.Fail(reason, now);
                outcome = new ProcessingOutcome(ProcessingResult.Failed, FailureReason: reason);
            }
            else
            {
                document.Complete([.. extraction.Pages.Select(p => p.Text)], now);

                // Applied again on every round: the fresh copy may have a category a user chose meanwhile.
                var categorized = classification is not null
                    && document.ApplyAutomaticCategory(classification.CategoryId, classification.Confidence);
                outcome = new ProcessingOutcome(
                    ProcessingResult.Completed,
                    PageCount: extraction.Pages.Count,
                    Category: categorized ? classification : null);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return outcome;
            }
            catch (ConcurrencyConflictException) when (round < MaxFinishRounds)
            {
                var current = await documents.GetForProcessingAsync(document.Id, cancellationToken);
                if (current is null)
                {
                    return ProcessingOutcome.Of(ProcessingResult.DocumentNotFound);
                }

                document = current;
            }
        }
    }
}
