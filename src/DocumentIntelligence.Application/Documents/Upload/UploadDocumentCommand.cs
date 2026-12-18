namespace DocumentIntelligence.Application.Documents.Upload;

/// <summary>
/// One file upload with its form fields as the client sent them; <see cref="UploadDocumentHandler"/>
/// validates them. The file content is passed separately as a stream.
/// </summary>
/// <param name="Title">Required document title.</param>
/// <param name="FileName">The file name the client sent; used for display only.</param>
/// <param name="CategoryId">A category ID chosen by the user, or null/empty to detect it automatically.</param>
/// <param name="Tags">Optional tags.</param>
/// <param name="Language"><c>auto</c>, <c>pl</c> or <c>en</c>; null means <c>auto</c>.</param>
/// <param name="IdempotencyKey">Optional value of the Idempotency-Key header.</param>
/// <param name="UploadedBy">Identifier of the user who uploads the file.</param>
public sealed record UploadDocumentCommand(
    string? Title,
    string? FileName,
    string? CategoryId,
    IReadOnlyList<string> Tags,
    string? Language,
    string? IdempotencyKey,
    string UploadedBy);
