namespace DocumentIntelligence.Api.Documents;

/// <summary>Body of <c>202 Accepted</c> for <c>POST /api/documents</c> (UPL-7).</summary>
/// <param name="DocumentId">ID of the new document, or of the earlier one for a repeated Idempotency-Key.</param>
/// <param name="Status">Processing status; <c>Queued</c> for a new upload.</param>
public sealed record UploadDocumentResponse(Guid DocumentId, string Status);
