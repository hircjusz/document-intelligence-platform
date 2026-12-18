using DocumentIntelligence.Application.Documents.Upload;
using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.UnitTests.Application.Upload;

public sealed class UploadDocumentHandlerTests
{
    private const string User = "user-1";
    private static readonly byte[] _pdf = "%PDF-1.7\n1 0 obj\n<<>>\nendobj\n%%EOF\n"u8.ToArray();
    private static readonly DateTimeOffset _now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private readonly UploadFakes _fakes = new();
    private readonly UploadDocumentHandler _handler;

    public UploadDocumentHandlerTests()
    {
        _handler = Create(new UploadPolicy());
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Stores_the_file_and_saves_a_queued_document_with_a_processing_request()
    {
        var category = Guid.NewGuid();
        _fakes.Categories.Add(category);

        var result = await UploadAsync(Command() with
        {
            Title = "  Invoice 12/2026 ",
            FileName = @"C:\fakepath\invoice.pdf",
            CategoryId = category.ToString(),
            Tags = ["2026", " vat ", ""],
            Language = "PL",
        });

        var accepted = Assert.IsType<UploadDocumentResult.Accepted>(result);
        Assert.Equal(DocumentStatus.Queued, accepted.Status);
        Assert.False(accepted.Replayed);

        var document = _fakes.Documents[accepted.DocumentId];
        Assert.Equal("Invoice 12/2026", document.Title);
        Assert.Equal("invoice.pdf", document.OriginalFileName);
        Assert.Equal("application/pdf", document.ContentType);
        Assert.Equal(_pdf.Length, document.SizeBytes);
        Assert.Equal(DocumentLanguage.Polish, document.Language);
        Assert.Equal(["2026", "vat"], document.Tags);
        Assert.Equal(category, document.CategoryId);
        Assert.Equal(CategorySource.User, document.CategorySource);
        Assert.Equal(User, document.UploadedBy);
        Assert.Equal(_now, document.UploadedAt);

        Assert.Equal(_pdf, _fakes.Files[accepted.DocumentId].Content);
        Assert.Equal("application/pdf", _fakes.Files[accepted.DocumentId].ContentType);
        Assert.Equal([accepted.DocumentId], _fakes.ProcessingRequests);
    }

    [Fact]
    public async Task Without_a_category_it_is_detected_later()
    {
        var accepted = Assert.IsType<UploadDocumentResult.Accepted>(await UploadAsync(Command()));

        Assert.Null(_fakes.Documents[accepted.DocumentId].CategoryId);
        Assert.Equal(DocumentLanguage.Auto, _fakes.Documents[accepted.DocumentId].Language);
    }

    [Fact]
    public async Task A_missing_file_name_gets_a_default()
    {
        var accepted = Assert.IsType<UploadDocumentResult.Accepted>(await UploadAsync(Command() with { FileName = null }));

        Assert.Equal(UploadDocumentHandler.DefaultFileName, _fakes.Documents[accepted.DocumentId].OriginalFileName);
    }

    [Fact]
    public async Task A_long_file_name_is_shortened_keeping_its_extension()
    {
        var accepted = Assert.IsType<UploadDocumentResult.Accepted>(
            await UploadAsync(Command() with { FileName = new string('a', 300) + ".pdf" }));

        var name = _fakes.Documents[accepted.DocumentId].OriginalFileName;
        Assert.Equal(Document.MaxFileNameLength, name.Length);
        Assert.EndsWith(".pdf", name, StringComparison.Ordinal);
    }

    public static TheoryData<UploadDocumentCommand, string> InvalidCommands => new()
    {
        { Command() with { Title = null }, "title" },
        { Command() with { Title = "   " }, "title" },
        { Command() with { Title = new string('t', Document.MaxTitleLength + 1) }, "title" },
        { Command() with { Language = "de" }, "language" },
        { Command() with { CategoryId = "not-a-guid" }, "categoryId" },
        { Command() with { CategoryId = Guid.Empty.ToString() }, "categoryId" },
        { Command() with { CategoryId = Guid.NewGuid().ToString() }, "categoryId" }, // does not exist
        { Command() with { Tags = [new string('x', Document.MaxTagLength + 1)] }, "tags" },
        { Command() with { Tags = [.. Enumerable.Range(0, UploadPolicy.MaxTags + 1).Select(i => $"t{i}")] }, "tags" },
        { Command() with { IdempotencyKey = "has space" }, "Idempotency-Key" },
        { Command() with { IdempotencyKey = new string('k', UploadPolicy.MaxIdempotencyKeyLength + 1) }, "Idempotency-Key" },
    };

    [Theory]
    [MemberData(nameof(InvalidCommands))]
    public async Task Invalid_fields_are_reported_and_nothing_is_stored(UploadDocumentCommand command, string field)
    {
        var result = await UploadAsync(command);

        var invalid = Assert.IsType<UploadDocumentResult.Invalid>(result);
        Assert.Contains(field, invalid.Errors.Keys);
        AssertNothingStored();
    }

    [Fact]
    public async Task A_renamed_executable_is_rejected_by_its_content()
    {
        var result = await UploadAsync(Command() with { FileName = "invoice.pdf" }, [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00]);

        Assert.IsType<UploadDocumentResult.UnsupportedType>(result);
        AssertNothingStored();
    }

    [Fact]
    public async Task An_empty_file_is_rejected()
    {
        Assert.IsType<UploadDocumentResult.UnsupportedType>(await UploadAsync(Command(), []));
        AssertNothingStored();
    }

    [Fact]
    public async Task A_file_over_the_limit_is_rejected_and_its_partial_blob_deleted()
    {
        var handler = Create(new UploadPolicy { MaxFileSizeBytes = _pdf.Length - 1 });

        using var content = new MemoryStream(_pdf);
        var result = await handler.HandleAsync(Command(), content, Cancellation);

        var tooLarge = Assert.IsType<UploadDocumentResult.TooLarge>(result);
        Assert.Equal(_pdf.Length - 1, tooLarge.MaxFileSizeBytes);
        Assert.Single(_fakes.DeletedFiles);
        AssertNothingStored();
    }

    [Fact]
    public async Task A_file_over_the_limit_is_rejected_even_when_storage_wraps_the_error()
    {
        _fakes.WrapStreamErrors = true;
        var handler = Create(new UploadPolicy { MaxFileSizeBytes = _pdf.Length - 1 });

        using var content = new MemoryStream(_pdf);
        var result = await handler.HandleAsync(Command(), content, Cancellation);

        Assert.IsType<UploadDocumentResult.TooLarge>(result);
        AssertNothingStored();
    }

    [Fact]
    public async Task When_the_database_save_fails_the_stored_file_is_deleted()
    {
        _fakes.FailNextSave = new InvalidOperationException("database down");

        await Assert.ThrowsAsync<InvalidOperationException>(() => UploadAsync(Command()));

        Assert.Single(_fakes.DeletedFiles);
        AssertNothingStored();
    }

    [Fact]
    public async Task When_the_file_upload_fails_the_partial_file_is_deleted()
    {
        _fakes.FailFileSave = new IOException("storage down");

        await Assert.ThrowsAsync<IOException>(() => UploadAsync(Command()));

        Assert.Single(_fakes.DeletedFiles);
        AssertNothingStored();
    }

    [Fact]
    public async Task The_same_idempotency_key_returns_the_first_document_without_storing_again()
    {
        var first = Assert.IsType<UploadDocumentResult.Accepted>(await UploadAsync(Command() with { IdempotencyKey = "abc-123" }));

        var second = Assert.IsType<UploadDocumentResult.Accepted>(await UploadAsync(Command() with { IdempotencyKey = "abc-123" }));

        Assert.Equal(first.DocumentId, second.DocumentId);
        Assert.True(second.Replayed);
        Assert.Single(_fakes.Documents);
        Assert.Single(_fakes.Files);
        Assert.Single(_fakes.ProcessingRequests);
    }

    [Fact]
    public async Task The_replay_reports_the_current_status()
    {
        var first = Assert.IsType<UploadDocumentResult.Accepted>(await UploadAsync(Command() with { IdempotencyKey = "abc-123" }));
        _fakes.Documents[first.DocumentId].StartProcessing(Guid.NewGuid(), _now);

        var second = Assert.IsType<UploadDocumentResult.Accepted>(await UploadAsync(Command() with { IdempotencyKey = "abc-123" }));

        Assert.Equal(DocumentStatus.Processing, second.Status);
    }

    [Fact]
    public async Task Idempotency_keys_are_per_user()
    {
        var first = Assert.IsType<UploadDocumentResult.Accepted>(await UploadAsync(Command() with { IdempotencyKey = "abc" }));

        var other = Assert.IsType<UploadDocumentResult.Accepted>(
            await UploadAsync(Command() with { IdempotencyKey = "abc", UploadedBy = "user-2" }));

        Assert.NotEqual(first.DocumentId, other.DocumentId);
        Assert.False(other.Replayed);
    }

    [Fact]
    public async Task A_concurrent_upload_with_the_same_key_returns_the_winner_and_removes_the_loser_file()
    {
        var winner = Guid.NewGuid();
        _fakes.BeforeSave = () =>
        {
            _fakes.BeforeSave = null;
            _fakes.Documents[winner] = Document.Upload(
                winner, "Winner", "w.pdf", "application/pdf", 10, DocumentLanguage.Auto, [], null, User, _now);
            _fakes.Keys[(User, "race")] = winner;
        };

        var result = Assert.IsType<UploadDocumentResult.Accepted>(await UploadAsync(Command() with { IdempotencyKey = "race" }));

        Assert.Equal(winner, result.DocumentId);
        Assert.True(result.Replayed);
        var loser = Assert.Single(_fakes.DeletedFiles);
        Assert.NotEqual(winner, loser);
        Assert.Empty(_fakes.Files);
        Assert.Empty(_fakes.ProcessingRequests);
    }

    private static UploadDocumentCommand Command() =>
        new(
            Title: "Invoice",
            FileName: "invoice.pdf",
            CategoryId: null,
            Tags: [],
            Language: null,
            IdempotencyKey: null,
            UploadedBy: User);

    private UploadDocumentHandler Create(UploadPolicy policy) =>
        new(_fakes, _fakes, _fakes, _fakes, _fakes, _fakes, policy, new FixedTime(_now));

    private async Task<UploadDocumentResult> UploadAsync(UploadDocumentCommand command, byte[]? content = null)
    {
        using var stream = new MemoryStream(content ?? _pdf);
        return await _handler.HandleAsync(command, stream, Cancellation);
    }

    private void AssertNothingStored()
    {
        Assert.Empty(_fakes.Files);
        Assert.Empty(_fakes.Documents);
        Assert.Empty(_fakes.ProcessingRequests);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
