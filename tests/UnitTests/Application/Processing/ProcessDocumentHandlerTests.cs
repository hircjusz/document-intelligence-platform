using DocumentIntelligence.Application.Classification;
using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Documents.Processing;
using DocumentIntelligence.Domain.Documents;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.UnitTests.Application.Processing;

public sealed class ProcessDocumentHandlerTests
{
    private readonly ProcessingFakes _fakes = new();
    private readonly ProcessingOptions _options = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Stores_the_pages_and_completes_the_document()
    {
        var document = _fakes.AddQueued();
        _fakes.Extract = (_, _) => Task.FromResult(ProcessingFakes.Pages(
            ("Faktura VAT nr 2026/12/001", TextSource.TextLayer, 1),
            ("Termin płatności: 14 dni, żółta gęś", TextSource.Recognition, 0.93)));

        var outcome = await HandleAsync(document);

        Assert.Equal(ProcessingResult.Completed, outcome.Result);
        Assert.Equal(2, outcome.PageCount);
        Assert.Equal([DocumentStatus.Processing, DocumentStatus.Completed], _fakes.SavedStatuses);
        Assert.Equal(["Faktura VAT nr 2026/12/001", "Termin płatności: 14 dni, żółta gęś"], document.Pages.Select(p => p.Text));
        Assert.Null(document.ProcessingAttemptId);
    }

    [Fact]
    public async Task Passes_the_file_type_and_language_to_the_extractor()
    {
        var document = _fakes.AddQueued("image/png");
        TextExtractionRequest? seen = null;
        _fakes.Extract = (request, _) =>
        {
            seen = request;
            return Task.FromResult(ProcessingFakes.Pages(("Faktura VAT nr 1, termin płatności", TextSource.Recognition, 0.9)));
        };

        await HandleAsync(document);

        Assert.Equal("image/png", seen!.ContentType);
        Assert.Equal(DocumentLanguage.Auto, seen.Language);
    }

    [Fact]
    public async Task A_missing_or_deleted_document_is_skipped()
    {
        var outcome = await Handler().HandleAsync(new ProcessDocument(Guid.NewGuid(), Guid.NewGuid(), ProcessingFakes.Now), Cancellation);

        Assert.Equal(ProcessingResult.DocumentNotFound, outcome.Result);
        Assert.Empty(_fakes.SavedStatuses);
        Assert.Equal(0, _fakes.Extractions);
    }

    [Fact]
    public async Task A_repeated_message_for_a_completed_document_changes_nothing()
    {
        var document = _fakes.AddQueued();
        await HandleAsync(document);
        var pages = document.Pages.ToList();
        _fakes.SavedStatuses.Clear();

        var outcome = await HandleAsync(document);

        Assert.Equal(ProcessingResult.AlreadyProcessed, outcome.Result);
        Assert.Empty(_fakes.SavedStatuses);
        Assert.Equal(1, _fakes.Extractions);
        Assert.Equal(pages, document.Pages);
    }

    [Fact]
    public async Task A_redelivered_message_restarts_a_document_left_processing()
    {
        var document = _fakes.AddQueued();
        document.StartProcessing(Guid.NewGuid(), ProcessingFakes.Now);

        var outcome = await HandleAsync(document);

        Assert.Equal(ProcessingResult.Completed, outcome.Result);
        Assert.Equal(DocumentStatus.Completed, document.Status);
    }

    [Theory]
    [InlineData(FailureReason.Encrypted)]
    [InlineData(FailureReason.UnsupportedFormat)]
    [InlineData(FailureReason.TooLarge)]
    public async Task A_content_problem_fails_the_document_with_its_reason(FailureReason reason)
    {
        var document = _fakes.AddQueued();
        _fakes.Extract = (_, _) => Task.FromResult(TextExtractionResult.Failed(reason));

        var outcome = await HandleAsync(document);

        Assert.Equal(ProcessingResult.Failed, outcome.Result);
        Assert.Equal(reason, outcome.FailureReason);
        Assert.Equal(DocumentStatus.Failed, document.Status);
        Assert.Equal(reason, document.FailureReason);
    }

    [Fact]
    public async Task Low_confidence_recognized_text_is_unreadable()
    {
        var document = _fakes.AddQueued("image/png");
        _fakes.Extract = (_, _) => Task.FromResult(ProcessingFakes.Pages(("Fktra VT nr 2O26 trmn pltnsc", TextSource.Recognition, 0.41)));

        var outcome = await HandleAsync(document);

        Assert.Equal(FailureReason.Unreadable, outcome.FailureReason);
        Assert.Empty(document.Pages);
    }

    [Fact]
    public async Task Almost_no_text_is_unreadable_even_with_high_confidence()
    {
        var document = _fakes.AddQueued("image/png");
        _fakes.Extract = (_, _) => Task.FromResult(ProcessingFakes.Pages(("ii", TextSource.Recognition, 0.95), (string.Empty, TextSource.Recognition, 0)));

        var outcome = await HandleAsync(document);

        Assert.Equal(FailureReason.Unreadable, outcome.FailureReason);
    }

    [Fact]
    public async Task A_missing_original_file_fails_with_processing_error()
    {
        var document = _fakes.AddQueued();
        _fakes.Files.Clear();

        var outcome = await HandleAsync(document);

        Assert.Equal(FailureReason.ProcessingError, outcome.FailureReason);
        Assert.Equal(0, _fakes.Extractions);
    }

    [Fact]
    public async Task An_extraction_that_times_out_fails_with_processing_error()
    {
        _options.ExtractionTimeout = TimeSpan.FromMilliseconds(50);
        var document = _fakes.AddQueued();
        _fakes.Extract = async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return TextExtractionResult.Failed(FailureReason.Unreadable);
        };

        var outcome = await HandleAsync(document);

        Assert.Equal(FailureReason.ProcessingError, outcome.FailureReason);
    }

    [Fact]
    public async Task A_transient_fault_propagates_and_leaves_the_document_processing()
    {
        var document = _fakes.AddQueued();
        _fakes.Extract = (_, _) => throw new IOException("Disk full.");

        await Assert.ThrowsAsync<IOException>(() => HandleAsync(document));

        Assert.Equal(DocumentStatus.Processing, document.Status);
    }

    [Fact]
    public async Task The_result_is_discarded_when_a_newer_attempt_took_over()
    {
        var document = _fakes.AddQueued();
        _fakes.Extract = (_, _) =>
        {
            document.StartProcessing(Guid.NewGuid(), ProcessingFakes.Now.AddMinutes(6)); // another delivery
            return Task.FromResult(ProcessingFakes.Pages(("Faktura VAT nr 1, termin płatności 14 dni", TextSource.TextLayer, 1)));
        };

        var outcome = await HandleAsync(document);

        Assert.Equal(ProcessingResult.Superseded, outcome.Result);
        Assert.Equal(DocumentStatus.Processing, document.Status);
        Assert.Empty(document.Pages);
    }

    [Fact]
    public async Task A_concurrent_edit_while_finishing_is_retried_on_a_fresh_copy()
    {
        var document = _fakes.AddQueued();
        Guid? attempt = null;
        _fakes.BeforeSave = d => attempt ??= d?.ProcessingAttemptId;
        _fakes.Extract = (_, _) =>
        {
            _fakes.SaveFailures.Enqueue(new ConcurrencyConflictException());
            return Task.FromResult(ProcessingFakes.Pages(("Faktura VAT nr 1, termin płatności 14 dni", TextSource.TextLayer, 1)));
        };
        var fresh = ProcessingFakes.NewDocument();
        _fakes.Reload = () =>
        {
            // The row as saved by the user's rename: same document, still owned by this attempt.
            var copy = ProcessingFakes.NewDocument(id: document.Id);
            copy.StartProcessing(attempt!.Value, ProcessingFakes.Now);
            copy.Rename("Renamed by the user");
            fresh = copy;
            return copy;
        };

        var outcome = await HandleAsync(document);

        Assert.Equal(ProcessingResult.Completed, outcome.Result);
        Assert.Equal(DocumentStatus.Completed, fresh.Status);
        Assert.Equal("Renamed by the user", fresh.Title);
        Assert.Single(fresh.Pages);
    }

    [Fact]
    public async Task A_completed_document_gets_the_detected_category()
    {
        var document = _fakes.AddQueued();
        _fakes.Extract = (_, _) => Task.FromResult(ProcessingFakes.Pages(
            ("Faktura VAT nr 2026/12/001", TextSource.TextLayer, 1),
            ("NIP 123-456-78-90", TextSource.TextLayer, 1)));

        var outcome = await HandleAsync(document);

        Assert.Equal(["Faktura VAT nr 2026/12/001", "NIP 123-456-78-90"], Assert.Single(_fakes.Classified));
        Assert.Equal(ProcessingFakes.InvoicesId, document.CategoryId);
        Assert.Equal(CategorySource.Automatic, document.CategorySource);
        Assert.Equal(0.75, document.CategoryConfidence);
        Assert.Equal(new ClassificationResult(ProcessingFakes.InvoicesId, 0.75), outcome.Category);
    }

    [Fact]
    public async Task A_category_chosen_by_the_user_is_kept_and_not_classified()
    {
        var document = _fakes.AddQueued();
        var chosen = Guid.NewGuid();
        document.ChangeCategory(chosen);

        var outcome = await HandleAsync(document);

        Assert.Equal(ProcessingResult.Completed, outcome.Result);
        Assert.Empty(_fakes.Classified);
        Assert.Null(outcome.Category);
        Assert.Equal(chosen, document.CategoryId);
        Assert.Equal(CategorySource.User, document.CategorySource);
        Assert.Null(document.CategoryConfidence);
    }

    [Fact]
    public async Task An_unreadable_document_is_not_classified()
    {
        var document = _fakes.AddQueued();
        _fakes.Extract = (_, _) => Task.FromResult(ProcessingFakes.Pages(("x", TextSource.Recognition, 0.9)));

        var outcome = await HandleAsync(document);

        Assert.Equal(ProcessingResult.Failed, outcome.Result);
        Assert.Empty(_fakes.Classified);
        Assert.Null(document.CategoryId);
    }

    [Fact]
    public async Task A_category_chosen_by_the_user_during_processing_wins()
    {
        var document = _fakes.AddQueued();
        var chosen = Guid.NewGuid();
        Guid? attempt = null;
        _fakes.BeforeSave = d => attempt ??= d?.ProcessingAttemptId;
        _fakes.Extract = (_, _) =>
        {
            _fakes.SaveFailures.Enqueue(new ConcurrencyConflictException());
            return Task.FromResult(ProcessingFakes.Pages(("Faktura VAT nr 1, termin płatności 14 dni", TextSource.TextLayer, 1)));
        };
        var fresh = document;
        _fakes.Reload = () =>
        {
            var copy = ProcessingFakes.NewDocument(id: document.Id);
            copy.StartProcessing(attempt!.Value, ProcessingFakes.Now);
            copy.ChangeCategory(chosen);
            fresh = copy;
            return copy;
        };

        var outcome = await HandleAsync(document);

        Assert.Equal(ProcessingResult.Completed, outcome.Result);
        Assert.Null(outcome.Category);
        Assert.Equal(chosen, fresh.CategoryId);
        Assert.Equal(CategorySource.User, fresh.CategorySource);
    }

    [Fact]
    public async Task Processing_again_replaces_an_automatic_category()
    {
        var document = _fakes.AddQueued();
        await HandleAsync(document);
        var contractsId = Guid.NewGuid();
        _fakes.Classify = _ => new ClassificationResult(contractsId, 0.5);

        document.Reprocess();
        await HandleAsync(document);

        Assert.Equal(contractsId, document.CategoryId);
        Assert.Equal(CategorySource.Automatic, document.CategorySource);
        Assert.Equal(0.5, document.CategoryConfidence);
    }

    [Fact]
    public async Task Failing_after_retries_marks_a_processing_document_failed()
    {
        var document = _fakes.AddQueued();
        document.StartProcessing(Guid.NewGuid(), ProcessingFakes.Now);

        var failed = await Handler().FailAfterRetriesAsync(document.Id, Cancellation);

        Assert.True(failed);
        Assert.Equal(FailureReason.ProcessingError, document.FailureReason);
    }

    [Fact]
    public async Task Failing_after_retries_leaves_a_finished_document_alone()
    {
        var document = _fakes.AddQueued();
        await HandleAsync(document);

        var failed = await Handler().FailAfterRetriesAsync(document.Id, Cancellation);

        Assert.False(failed);
        Assert.Equal(DocumentStatus.Completed, document.Status);
    }

    private Task<ProcessingOutcome> HandleAsync(Document document) =>
        Handler().HandleAsync(new ProcessDocument(document.Id, Guid.NewGuid(), ProcessingFakes.Now), Cancellation);

    private ProcessDocumentHandler Handler() =>
        new(_fakes, _fakes, _fakes, _fakes, _fakes, Options.Create(_options), TimeProvider.System);
}
