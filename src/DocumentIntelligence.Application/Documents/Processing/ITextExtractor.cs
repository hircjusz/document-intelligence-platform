using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Application.Documents.Processing;

/// <summary>
/// Extracts the text of a document, page by page (ADR 0008). Implementations read a PDF's text
/// layer where it is usable and run OCR on everything else. Results carry no engine detail.
/// </summary>
public interface ITextExtractor
{
    /// <summary>
    /// Extracts the text of <paramref name="request"/>. Content problems (unreadable, unsupported,
    /// encrypted, too large) come back as a failed result; an exception means a fault that may go
    /// away on a retry (a missing tool, a crashed process, a full disk).
    /// </summary>
    Task<TextExtractionResult> ExtractAsync(TextExtractionRequest request, CancellationToken cancellationToken);
}

/// <param name="Content">The original file, read once from the start.</param>
/// <param name="ContentType">Media type detected at upload from the content signature.</param>
/// <param name="Language">Language chosen at upload; Auto means Polish and English together (PRC-3).</param>
public sealed record TextExtractionRequest(Stream Content, string ContentType, DocumentLanguage Language);
