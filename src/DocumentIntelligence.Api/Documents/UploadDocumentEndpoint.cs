using System.Diagnostics;
using System.Text;
using DocumentIntelligence.Application.Documents.Upload;
using DocumentIntelligence.Infrastructure.Telemetry;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;

namespace DocumentIntelligence.Api.Documents;

/// <summary>
/// <c>POST /api/documents</c>: one file plus its fields as <c>multipart/form-data</c> (UPL-5, UPL-7).
/// The body is read section by section with <see cref="MultipartReader"/> and the file is streamed
/// straight to storage, so it is never buffered in memory or on disk (NFR-PERF-1). Because of that,
/// the text fields must come before the <c>file</c> part; parts after it are ignored.
/// </summary>
internal static partial class UploadDocumentEndpoint
{
    public const string FileField = "file";
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotent-Replayed";

    /// <summary>Room for the multipart boundaries, part headers and text fields around the file.</summary>
    public const long RequestOverheadBytes = 1024 * 1024;

    private const int MaxFieldLength = 4 * 1024;
    private const int MaxTextParts = 100;

    public static async Task<IResult> HandleAsync(
        HttpContext httpContext,
        [FromServices] UploadDocumentHandler handler,
        [FromServices] UploadPolicy policy,
        [FromServices] ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var request = httpContext.Request;
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var mediaType)
            || !mediaType.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase)
            || HeaderUtilities.RemoveQuotes(mediaType.Boundary) is not { Length: > 0 } boundary)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status415UnsupportedMediaType,
                title: "Unsupported request format",
                detail: "Send the file as multipart/form-data.");
        }

        // Kestrel's default limit (about 28.6 MB) is below the 50 MB file limit (UPL-4).
        if (httpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } sizeFeature)
        {
            sizeFeature.MaxRequestBodySize = policy.MaxFileSizeBytes + RequestOverheadBytes;
        }

        var fields = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var reader = new MultipartReader(boundary.ToString(), request.Body)
        {
            // The file is limited by the handler; this only stops a runaway part.
            BodyLengthLimit = policy.MaxFileSizeBytes + RequestOverheadBytes,
        };

        try
        {
            var textParts = 0;
            while (await reader.ReadNextSectionAsync(cancellationToken) is { } section)
            {
                if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition)
                    || !disposition.DispositionType.Equals("form-data", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var name = HeaderUtilities.RemoveQuotes(disposition.Name).ToString();
                if (name.Equals(FileField, StringComparison.OrdinalIgnoreCase) && disposition.IsFileDisposition())
                {
                    var fileName = HeaderUtilities.RemoveQuotes(
                        disposition.FileNameStar.HasValue ? disposition.FileNameStar : disposition.FileName).ToString();
                    var command = new UploadDocumentCommand(
                        Title: First(fields, "title"),
                        FileName: fileName,
                        CategoryId: First(fields, "categoryId"),
                        Tags: fields.TryGetValue("tags", out var tags) ? tags : [],
                        Language: First(fields, "language"),
                        IdempotencyKey: request.Headers[IdempotencyKeyHeader].FirstOrDefault(),
                        UploadedBy: CurrentUser.GetId(httpContext.User));

                    var result = await handler.HandleAsync(command, section.Body, cancellationToken);
                    if (result is UploadDocumentResult.Accepted accepted)
                    {
                        // Start of the document's trail through the logs and traces (NFR-OPS-1).
                        DocumentTelemetry.TagDocument(Activity.Current, accepted.DocumentId);
                        var logger = loggerFactory.CreateLogger(typeof(UploadDocumentEndpoint));
                        LogAccepted(logger, accepted.DocumentId, accepted.Replayed);
                    }

                    return ToHttpResult(httpContext, result);
                }

                if (++textParts > MaxTextParts)
                {
                    return BadForm("The form has too many fields.");
                }

                if (await ReadFieldAsync(section, cancellationToken) is not { } value)
                {
                    return BadForm($"The field '{name}' is longer than {MaxFieldLength} characters.");
                }

                if (!fields.TryGetValue(name, out var values))
                {
                    fields[name] = values = [];
                }

                values.Add(value);
            }
        }
        catch (BadHttpRequestException e) when (e.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return TooLarge(policy.MaxFileSizeBytes);
        }
        catch (InvalidDataException)
        {
            return BadForm("The multipart body is malformed.");
        }

        return TypedResults.ValidationProblem(
            new Dictionary<string, string[]> { [FileField] = ["A file is required."] },
            title: "The upload is not valid");
    }

    private static IResult ToHttpResult(HttpContext httpContext, UploadDocumentResult result)
    {
        switch (result)
        {
            case UploadDocumentResult.Accepted accepted:
                if (accepted.Replayed)
                {
                    httpContext.Response.Headers[ReplayedHeader] = "true";
                }

                // The status endpoint comes with Stage 1 task 7.
                return TypedResults.Accepted(
                    $"/api/documents/{accepted.DocumentId}/status",
                    new UploadDocumentResponse(accepted.DocumentId, accepted.Status.ToString()));

            case UploadDocumentResult.Invalid invalid:
                return TypedResults.ValidationProblem(invalid.Errors, title: "The upload is not valid");

            case UploadDocumentResult.UnsupportedType:
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status415UnsupportedMediaType,
                    title: "Unsupported file type",
                    detail: "Upload a PDF, PNG, JPG or TIFF file.");

            case UploadDocumentResult.TooLarge tooLarge:
                return TooLarge(tooLarge.MaxFileSizeBytes);

            default:
                throw new InvalidOperationException($"Unknown upload result {result.GetType().Name}.");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Accepted upload of document {DocumentId} (replayed {Replayed})")]
    private static partial void LogAccepted(ILogger logger, Guid documentId, bool replayed);

    private static ProblemHttpResult TooLarge(long maxBytes) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status413PayloadTooLarge,
            title: "File too large",
            detail: $"The file is larger than the {FormatSize(maxBytes)} limit.");

    private static ProblemHttpResult BadForm(string detail) =>
        TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The upload is not valid", detail: detail);

    private static string FormatSize(long bytes) =>
        bytes % (1024 * 1024) == 0 ? $"{bytes / (1024 * 1024)} MB" : $"{bytes} bytes";

    private static string? First(Dictionary<string, List<string>> fields, string name) =>
        fields.TryGetValue(name, out var values) ? values[0] : null;

    /// <summary>Reads a text part, or returns null when it is longer than the field limit.</summary>
    private static async Task<string?> ReadFieldAsync(MultipartSection section, CancellationToken cancellationToken)
    {
        using var streamReader = new StreamReader(section.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        var buffer = new char[MaxFieldLength + 1];
        var length = await streamReader.ReadBlockAsync(buffer.AsMemory(), cancellationToken);
        return length > MaxFieldLength ? null : new string(buffer, 0, length);
    }
}
